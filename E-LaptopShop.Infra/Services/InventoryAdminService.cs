using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services
{
    public class InventoryAdminService : IInventoryAdminService
    {
        private const int MaxStocktakeItems = 500;

        private static readonly Dictionary<string, InventoryTransactionType> AdjustReasons =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Adjustment"] = InventoryTransactionType.Adjustment,
                ["Damaged"] = InventoryTransactionType.Damaged,
                ["Return"] = InventoryTransactionType.Return,
                ["Transfer"] = InventoryTransactionType.Transfer,
                ["Expired"] = InventoryTransactionType.Expired,
            };

        private readonly ApplicationDbContext _db;
        private readonly IAuditLogger _audit;
        private readonly IInventoryNotifier? _notifier;
        private readonly ILogger<InventoryAdminService> _logger;

        public InventoryAdminService(ApplicationDbContext db, IAuditLogger audit, ILogger<InventoryAdminService> logger,
            IInventoryNotifier? notifier = null)
        {
            _db = db;
            _audit = audit;
            _logger = logger;
            _notifier = notifier;
        }

        // ═══════════════════════════════ Tồn kho ═══════════════════════════════

        private IQueryable<InventoryListItemDto> ProjectInventory(IQueryable<Inventory> source)
        {
            var since = DateTime.UtcNow.AddDays(-30);
            return source.Select(inv => new InventoryListItemDto
            {
                InventoryId = inv.Id,
                ProductId = inv.ProductId,
                ProductName = inv.Product.Name,
                VariantId = inv.VariantId,
                Sku = inv.Variant != null ? inv.Variant.SKU : null,
                VariantName = inv.Variant != null ? inv.Variant.Name : null,
                VariantActive = inv.Variant != null ? inv.Variant.IsActive : (bool?)null,
                HasVariants = inv.Product.ProductVariants.Any(v => v.IsActive),
                // Dòng cấp sản phẩm của sản phẩm đã có biến thể đang bán: tồn cũ, không còn là đơn vị bán
                IsSellableUnit = inv.VariantId != null ? inv.Variant!.IsActive : !inv.Product.ProductVariants.Any(v => v.IsActive),
                Slug = inv.Product.Slug,
                ImageUrl = (inv.Variant != null && inv.Variant.Image != null ? inv.Variant.Image.ImageUrl : null)
                    ?? inv.Product.ProductImages
                        .OrderByDescending(i => i.IsMain).ThenBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                        .Select(i => i.ImageUrl).FirstOrDefault(),
                CategoryName = inv.Product.Category != null ? inv.Product.Category.Name : null,
                BrandName = inv.Product.Brand != null ? inv.Product.Brand.Name : null,
                ProductActive = inv.Product.IsActive,
                Price = inv.Variant != null ? inv.Variant.Price : inv.Product.Price,
                CurrentStock = inv.CurrentStock,
                MinimumStock = inv.MinimumStock,
                ReorderPoint = inv.ReorderPoint,
                AverageCost = inv.AverageCost,
                LastPurchasePrice = inv.LastPurchasePrice,
                StockValue = inv.CurrentStock > 0 ? inv.CurrentStock * inv.AverageCost : 0,
                Location = inv.Location,
                Status = inv.Status == InventoryStatus.Discontinued ? "Discontinued"
                       : inv.CurrentStock <= 0 ? "OutOfStock"
                       : inv.CurrentStock <= inv.MinimumStock ? "LowStock" : "InStock",
                // Bán ròng 30 ngày = −(xuất theo đơn + hoàn kho do hủy đơn)
                Sold30Days = -(inv.HistoryRecords
                    .Where(h => h.ReferenceType == StockLedger.RefOrder && h.TransactionDate >= since)
                    .Sum(h => (int?)h.Quantity) ?? 0),
                // Phiếu nhập theo sản phẩm: hàng về nhập vào đơn vị bán mặc định (StockLedger.GetOrCreateAsync không variantId)
                // → chỉ tính cho dòng đó, tránh cộng trùng trên mọi biến thể
                IncomingQuantity = (inv.VariantId == null
                        ? !inv.Product.ProductVariants.Any(v => v.IsActive)
                        : inv.Variant!.IsActive && (inv.Variant.IsDefault || inv.Product.ProductVariants.Count(v => v.IsActive) == 1))
                    ? _db.SupplierOrderItems
                        .Where(si => si.ProductId == inv.ProductId
                                  && (si.SupplierOrder.Status == PurchaseStatuses.Pending || si.SupplierOrder.Status == PurchaseStatuses.Partial))
                        .Sum(si => (int?)(si.Quantity - si.ReceivedQuantity)) ?? 0
                    : 0,
                LastUpdated = inv.LastUpdated
            });
        }

        public async Task<PagedResult<InventoryListItemDto>> GetInventoryAsync(InventoryQueryParams query, CancellationToken ct = default)
        {
            var page = Math.Max(query.Page, 1);
            var pageSize = query.PageSize is < 1 or > 200 ? 20 : query.PageSize;

            var q = _db.Inventories.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim();
                q = int.TryParse(s, out var pid)
                    ? q.Where(i => i.ProductId == pid || i.Product.Name.Contains(s)
                                || (i.Variant != null && i.Variant.SKU.Contains(s)))
                    : q.Where(i => i.Product.Name.Contains(s) || (i.Location != null && i.Location.Contains(s))
                                || (i.Variant != null && (i.Variant.SKU.Contains(s) || (i.Variant.Name != null && i.Variant.Name.Contains(s)))));
            }
            if (query.ProductId.HasValue) q = q.Where(i => i.ProductId == query.ProductId);
            if (query.CategoryId.HasValue) q = q.Where(i => i.Product.CategoryId == query.CategoryId);
            if (query.BrandId.HasValue) q = q.Where(i => i.Product.BrandId == query.BrandId);
            q = (query.Status ?? "all").ToLowerInvariant() switch
            {
                "in" => q.Where(i => i.CurrentStock > i.MinimumStock),
                "low" => q.Where(i => i.CurrentStock > 0 && i.CurrentStock <= i.MinimumStock),
                "out" => q.Where(i => i.CurrentStock <= 0),
                "reorder" => q.Where(i => i.CurrentStock <= i.ReorderPoint),
                _ => q
            };

            var total = await q.CountAsync(ct);
            var projected = ProjectInventory(q);
            IOrderedQueryable<InventoryListItemDto> ordered = (query.SortBy ?? "").ToLowerInvariant() switch
            {
                "name" => query.Desc ? projected.OrderByDescending(x => x.ProductName) : projected.OrderBy(x => x.ProductName),
                "stock" => query.Desc ? projected.OrderByDescending(x => x.CurrentStock) : projected.OrderBy(x => x.CurrentStock),
                "value" => query.Desc ? projected.OrderByDescending(x => x.StockValue) : projected.OrderBy(x => x.StockValue),
                "sold" => query.Desc ? projected.OrderByDescending(x => x.Sold30Days) : projected.OrderBy(x => x.Sold30Days),
                "updated" => query.Desc ? projected.OrderByDescending(x => x.LastUpdated) : projected.OrderBy(x => x.LastUpdated),
                // Mặc định: cần chú ý trước (hết → sắp hết → còn), rồi theo tên
                _ => projected.OrderBy(x => x.CurrentStock <= 0 ? 0 : x.CurrentStock <= x.MinimumStock ? 1 : 2).ThenBy(x => x.ProductName)
            };
            // Phân trang ổn định: các dòng biến thể của cùng sản phẩm đứng cạnh nhau, theo SKU
            var items = await ordered.ThenBy(x => x.ProductId).ThenBy(x => x.Sku).ThenBy(x => x.InventoryId)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return new PagedResult<InventoryListItemDto>(items, page, pageSize, total);
        }

        public async Task<InventorySummaryDto> GetSummaryAsync(CancellationToken ct = default)
        {
            // Hàng thực có: bỏ dòng cấp sản phẩm cũ của sản phẩm đã chuyển sang biến thể (tránh đếm trùng tồn)
            var stock = await _db.Inventories.AsNoTracking()
                .Where(i => i.VariantId != null || !i.Product.ProductVariants.Any(v => v.IsActive))
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Units = g.Sum(i => i.CurrentStock > 0 ? i.CurrentStock : 0),
                    Value = g.Sum(i => i.CurrentStock > 0 ? i.CurrentStock * i.AverageCost : 0)
                })
                .FirstOrDefaultAsync(ct);

            // Cảnh báo / đếm đơn vị bán: sản phẩm không biến thể + biến thể đang bán
            var inv = await _db.Inventories.AsNoTracking()
                .Where(i => (i.VariantId != null && i.Variant!.IsActive)
                         || (i.VariantId == null && !i.Product.ProductVariants.Any(v => v.IsActive)))
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Total = g.Count(),
                    Variants = g.Count(i => i.VariantId != null),
                    Low = g.Count(i => i.CurrentStock > 0 && i.CurrentStock <= i.MinimumStock),
                    Out = g.Count(i => i.CurrentStock <= 0),
                    Reorder = g.Count(i => i.CurrentStock <= i.ReorderPoint)
                })
                .FirstOrDefaultAsync(ct);

            var totalProducts = await _db.Inventories.AsNoTracking().Select(i => i.ProductId).Distinct().CountAsync(ct);

            var openPo = _db.SupplierOrders.AsNoTracking()
                .Where(o => o.Status == PurchaseStatuses.Pending || o.Status == PurchaseStatuses.Partial);

            return new InventorySummaryDto
            {
                TotalProducts = totalProducts,
                TotalSellableUnits = inv?.Total ?? 0,
                TotalVariants = inv?.Variants ?? 0,
                TotalUnits = stock?.Units ?? 0,
                StockValue = stock?.Value ?? 0,
                LowStockCount = inv?.Low ?? 0,
                OutOfStockCount = inv?.Out ?? 0,
                ReorderCount = inv?.Reorder ?? 0,
                OpenPurchaseOrders = await openPo.CountAsync(ct),
                IncomingUnits = await openPo.SelectMany(o => o.Items).SumAsync(i => (int?)(i.Quantity - i.ReceivedQuantity), ct) ?? 0,
                StocktakesInProgress = await _db.StocktakeSessions.CountAsync(s => s.Status == StocktakeStatuses.Counting, ct),
                StocktakesWaitingApproval = await _db.StocktakeSessions.CountAsync(s => s.Status == StocktakeStatuses.Submitted, ct),
            };
        }

        public async Task<PagedResult<InventoryMovementDto>> GetMovementsAsync(InventoryMovementQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(query.Page, 1);
            var pageSize = query.PageSize is < 1 or > 200 ? 30 : query.PageSize;

            var q = _db.InventoryHistories.AsNoTracking().AsQueryable();
            if (query.ProductId.HasValue) q = q.Where(h => h.Inventory.ProductId == query.ProductId);
            if (query.VariantId.HasValue) q = q.Where(h => h.Inventory.VariantId == query.VariantId);
            if (!string.IsNullOrWhiteSpace(query.Type)) q = q.Where(h => h.TransactionType == query.Type);
            if (query.From.HasValue)
            {
                var start = VnTime.DayStartUtc(query.From.Value);
                q = q.Where(h => h.TransactionDate >= start);
            }
            if (query.To.HasValue)
            {
                var end = VnTime.NextDayStartUtc(query.To.Value);
                q = q.Where(h => h.TransactionDate < end);
            }
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim();
                q = q.Where(h => h.Inventory.Product.Name.Contains(s) || (h.Notes != null && h.Notes.Contains(s))
                              || (h.CreatedBy != null && h.CreatedBy.Contains(s))
                              || (h.Inventory.Variant != null && h.Inventory.Variant.SKU.Contains(s)));
            }

            var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(h => h.TransactionDate).ThenByDescending(h => h.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(h => new InventoryMovementDto
                {
                    Id = h.Id,
                    ProductId = h.Inventory.ProductId,
                    ProductName = h.Inventory.Product.Name,
                    VariantId = h.Inventory.VariantId,
                    Sku = h.Inventory.Variant != null ? h.Inventory.Variant.SKU : null,
                    VariantName = h.Inventory.Variant != null ? h.Inventory.Variant.Name : null,
                    TransactionType = h.TransactionType,
                    Quantity = h.Quantity,
                    UnitCost = h.UnitCost,
                    TransactionDate = h.TransactionDate,
                    ReferenceType = h.ReferenceType,
                    ReferenceId = h.ReferenceId,
                    Notes = h.Notes,
                    CreatedBy = h.CreatedBy
                })
                .ToListAsync(ct);

            await FillReferenceCodesAsync(items, ct);
            return new PagedResult<InventoryMovementDto>(items, page, pageSize, total);
        }

        private async Task FillReferenceCodesAsync(List<InventoryMovementDto> items, CancellationToken ct)
        {
            List<int> Ids(string type) => items.Where(i => i.ReferenceType == type && i.ReferenceId.HasValue)
                                              .Select(i => i.ReferenceId!.Value).Distinct().ToList();

            var orderIds = Ids(StockLedger.RefOrder);
            var poIds = Ids(StockLedger.RefSupplierOrder);
            var stIds = Ids(StockLedger.RefStocktake);

            var orders = orderIds.Count == 0 ? new Dictionary<int, string>()
                : await _db.Orders.AsNoTracking().Where(o => orderIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.OrderNumber, ct);
            var pos = poIds.Count == 0 ? new Dictionary<int, string>()
                : await _db.SupplierOrders.AsNoTracking().Where(o => poIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.PurchaseNumber, ct);
            var sts = stIds.Count == 0 ? new Dictionary<int, string>()
                : await _db.StocktakeSessions.AsNoTracking().Where(s => stIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Code, ct);

            foreach (var i in items.Where(i => i.ReferenceId.HasValue))
            {
                var id = i.ReferenceId!.Value;
                i.ReferenceCode = i.ReferenceType switch
                {
                    StockLedger.RefOrder => orders.GetValueOrDefault(id),
                    StockLedger.RefSupplierOrder => pos.GetValueOrDefault(id),
                    StockLedger.RefStocktake => sts.GetValueOrDefault(id),
                    _ => null
                };
            }
        }

        private Task<InventoryListItemDto> GetItemAsync(int inventoryId, CancellationToken ct) =>
            ProjectInventory(_db.Inventories.AsNoTracking().Where(i => i.Id == inventoryId)).FirstAsync(ct);

        /// <summary>
        /// variantId (tùy chọn) phải là biến thể của chính sản phẩm → 400 nếu không.
        /// Bỏ trống: StockLedger chọn dòng cấp sản phẩm / biến thể duy nhất / biến thể mặc định (422 VARIANT_REQUIRED nếu không xác định được).
        /// </summary>
        private async Task EnsureVariantOfProductAsync(int productId, int? variantId, CancellationToken ct)
        {
            if (variantId is not int vid) return;
            if (vid <= 0 || !await _db.ProductVariants.AsNoTracking().AnyAsync(v => v.Id == vid && v.ProductId == productId, ct))
                throw new ValidationException($"Phiên bản #{vid} không thuộc sản phẩm #{productId}.",
                    new { productId, variantId = vid }, code: "VARIANT_NOT_IN_PRODUCT");
        }

        public async Task<InventoryListItemDto> AdjustAsync(int actorUserId, int productId, AdjustStockRequest request, CancellationToken ct = default)
        {
            if (!AdjustReasons.TryGetValue(request.Reason ?? "", out var type))
                throw new ValidationException("Lý do điều chỉnh không hợp lệ (Adjustment, Damaged, Return, Transfer, Expired).");
            var note = (request.Note ?? "").Trim();
            if (note.Length < 5)
                throw new ValidationException("Vui lòng ghi rõ lý do điều chỉnh (ít nhất 5 ký tự).");
            var setMode = string.Equals(request.Mode, "set", StringComparison.OrdinalIgnoreCase);
            if (setMode && request.Quantity < 0)
                throw new ValidationException("Số tồn mới không được âm.");
            await EnsureVariantOfProductAsync(productId, request.VariantId, ct);

            var actor = await StockLedger.ActorNameAsync(_db, actorUserId, ct);
            var (inventoryId, variantId, oldStock, newStock, productStock) = await StockLedger.WithConcurrencyRetryAsync(_db, async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var inv = await StockLedger.GetOrCreateAsync(_db, productId, ct, request.VariantId);
                var before = inv.CurrentStock;
                var delta = setMode ? request.Quantity - before : request.Quantity;
                if (delta == 0)
                    throw new ValidationException("Số lượng không thay đổi.");
                if (before + delta < 0)
                    throw new ValidationException($"Không thể trừ {-delta}: tồn hiện tại chỉ còn {before}.");

                StockLedger.Apply(_db, inv, delta, type, inv.AverageCost, StockLedger.RefManual, null,
                    $"Điều chỉnh tay: {note}", actor, DateTime.UtcNow);
                _audit.Add("Inventory", productId.ToString(), "ADJUST",
                    oldValues: new { stock = before, variantId = inv.VariantId },
                    newValues: new { stock = inv.CurrentStock, delta, reason = type.ToString(), note,
                                     variantId = inv.VariantId, sku = inv.Variant?.SKU, inventoryId = inv.Id },
                    userId: actorUserId);
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return (inv.Id, inv.VariantId, before, inv.CurrentStock, inv.Product?.InStock ?? inv.CurrentStock);
            });

            _logger.LogInformation("Inventory product {ProductId} variant {VariantId}: {Old} → {New} by user {User}",
                productId, variantId, oldStock, newStock, actorUserId);
            // Kênh realtime báo tồn theo sản phẩm → gửi tổng tồn của sản phẩm (= tồn dòng khi không có biến thể)
            await NotifyAsync(productId, productStock, ct);
            return await GetItemAsync(inventoryId, ct);
        }

        public async Task<InventoryListItemDto> UpdateSettingsAsync(int actorUserId, int productId, UpdateInventorySettingsRequest request, CancellationToken ct = default)
        {
            if (request.MinimumStock < 0 || request.ReorderPoint < 0)
                throw new ValidationException("Mức tồn tối thiểu và điểm đặt hàng lại không được âm.");
            if (request.ReorderPoint < request.MinimumStock)
                throw new ValidationException("Điểm đặt hàng lại phải lớn hơn hoặc bằng mức tồn tối thiểu.");
            var location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();
            if (location is { Length: > 100 })
                throw new ValidationException("Vị trí kho tối đa 100 ký tự.");

            await EnsureVariantOfProductAsync(productId, request.VariantId, ct);

            var inventoryId = await StockLedger.WithConcurrencyRetryAsync(_db, async () =>
            {
                var inv = await StockLedger.GetOrCreateAsync(_db, productId, ct, request.VariantId);
                var old = new { inv.MinimumStock, inv.ReorderPoint, inv.Location, inv.VariantId };
                inv.MinimumStock = request.MinimumStock;
                inv.ReorderPoint = request.ReorderPoint;
                inv.Location = location;
                inv.Status = StockLedger.ComputeStatus(inv);
                inv.LastUpdated = DateTime.UtcNow;
                _audit.Add("Inventory", productId.ToString(), "SETTINGS", old,
                    new { inv.MinimumStock, inv.ReorderPoint, inv.Location, inv.VariantId, sku = inv.Variant?.SKU, inventoryId = inv.Id },
                    actorUserId);
                await _db.SaveChangesAsync(ct);
                return inv.Id;
            });

            return await GetItemAsync(inventoryId, ct);
        }

        public async Task<List<ReorderSuggestionDto>> GetReorderSuggestionsAsync(int take, CancellationToken ct = default)
        {
            take = take is < 1 or > 200 ? 50 : take;
            var rows = await ProjectInventory(_db.Inventories.AsNoTracking()
                    .Where(i => i.Product.IsActive && i.Status != InventoryStatus.Discontinued))
                // Chỉ đơn vị bán: bỏ dòng cấp sản phẩm cũ của sản phẩm đã có biến thể và biến thể ngừng bán
                .Where(x => x.IsSellableUnit && x.CurrentStock + x.IncomingQuantity <= x.ReorderPoint)
                .OrderBy(x => x.CurrentStock - x.ReorderPoint).ThenByDescending(x => x.Sold30Days)
                .Take(take)
                .ToListAsync(ct);

            return rows.Select(x =>
            {
                // Mục tiêu: đủ bán ~45 ngày, tối thiểu gấp đôi điểm đặt hàng lại
                var target = Math.Max(x.ReorderPoint * 2, (int)Math.Ceiling(x.Sold30Days * 1.5));
                return new ReorderSuggestionDto
                {
                    ProductId = x.ProductId,
                    ProductName = x.ProductName,
                    VariantId = x.VariantId,
                    Sku = x.Sku,
                    VariantName = x.VariantName,
                    ImageUrl = x.ImageUrl,
                    CurrentStock = x.CurrentStock,
                    ReorderPoint = x.ReorderPoint,
                    IncomingQuantity = x.IncomingQuantity,
                    Sold30Days = x.Sold30Days,
                    SuggestedQuantity = Math.Max(target - x.CurrentStock - x.IncomingQuantity, 1),
                    LastPurchasePrice = x.LastPurchasePrice > 0 ? x.LastPurchasePrice : x.AverageCost
                };
            }).ToList();
        }

        private async Task NotifyAsync(int productId, int newStock, CancellationToken ct)
        {
            if (_notifier == null) return;
            try { await _notifier.InventoryUpdatedAsync(productId, newStock, ct); }
            catch (Exception ex) { _logger.LogWarning(ex, "SignalR push failed for product {ProductId}", productId); }
        }

        // ═══════════════════════════════ Kiểm kho ═══════════════════════════════

        public async Task<PagedResult<StocktakeListItemDto>> GetStocktakesAsync(string? status, int page, int pageSize, CancellationToken ct = default)
        {
            page = Math.Max(page, 1);
            pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;
            var q = _db.StocktakeSessions.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
                q = q.Where(s => s.Status == status);

            var total = await q.CountAsync(ct);
            var items = await ProjectSession(q.OrderByDescending(s => s.Id).Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);
            return new PagedResult<StocktakeListItemDto>(items, page, pageSize, total);
        }

        private static IQueryable<StocktakeListItemDto> ProjectSession(IQueryable<StocktakeSession> q) =>
            q.Select(s => new StocktakeListItemDto
            {
                Id = s.Id,
                Code = s.Code,
                Title = s.Title,
                Status = s.Status,
                Scope = s.Scope,
                ItemCount = s.Items.Count(),
                CountedCount = s.Items.Count(i => i.CountedQuantity != null),
                DiscrepancyCount = s.Items.Count(i => i.CountedQuantity != null && i.CountedQuantity != i.SystemQuantity),
                DiscrepancyUnits = s.Items.Where(i => i.CountedQuantity != null).Sum(i => (int?)(i.CountedQuantity!.Value - i.SystemQuantity)) ?? 0,
                DiscrepancyValue = s.Items.Where(i => i.CountedQuantity != null)
                    .Sum(i => (decimal?)((i.CountedQuantity!.Value - i.SystemQuantity) * i.Inventory.AverageCost)) ?? 0,
                CreatedByName = s.CreatedBy != null ? (s.CreatedBy.FirstName + " " + s.CreatedBy.LastName).Trim() : null,
                CreatedAt = s.CreatedAt,
                SubmittedByName = s.SubmittedBy != null ? (s.SubmittedBy.FirstName + " " + s.SubmittedBy.LastName).Trim() : null,
                SubmittedAt = s.SubmittedAt,
                ReviewedByName = s.ReviewedBy != null ? (s.ReviewedBy.FirstName + " " + s.ReviewedBy.LastName).Trim() : null,
                ReviewedAt = s.ReviewedAt
            });

        public async Task<StocktakeDetailDto> GetStocktakeAsync(int id, CancellationToken ct = default)
        {
            var head = await ProjectSession(_db.StocktakeSessions.AsNoTracking().Where(s => s.Id == id)).FirstOrDefaultAsync(ct)
                       ?? throw new NotFoundException("Không tìm thấy phiếu kiểm kho.");
            var extra = await _db.StocktakeSessions.AsNoTracking().Where(s => s.Id == id)
                .Select(s => new { s.Notes, s.ReviewNote }).FirstAsync(ct);

            var items = await _db.StocktakeItems.AsNoTracking()
                .Where(i => i.SessionId == id)
                .OrderBy(i => i.Inventory.Location).ThenBy(i => i.Product.Name)
                .Select(i => new StocktakeItemDto
                {
                    Id = i.Id,
                    InventoryId = i.InventoryId,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    ImageUrl = i.Product.ProductImages
                        .OrderByDescending(p => p.IsMain).ThenBy(p => p.DisplayOrder).Select(p => p.ImageUrl).FirstOrDefault(),
                    Location = i.Inventory.Location,
                    SystemQuantity = i.SystemQuantity,
                    CurrentStock = i.Inventory.CurrentStock,
                    CountedQuantity = i.CountedQuantity,
                    Difference = i.CountedQuantity != null ? i.CountedQuantity - i.SystemQuantity : null,
                    AdjustedQuantity = i.AdjustedQuantity,
                    UnitCost = i.Inventory.AverageCost,
                    Note = i.Note,
                    CountedByName = _db.Users.Where(u => u.Id == i.CountedByUserId)
                        .Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefault(),
                    CountedAt = i.CountedAt
                })
                .ToListAsync(ct);

            var dto = new StocktakeDetailDto { Notes = extra.Notes, ReviewNote = extra.ReviewNote, Items = items };
            CopyHead(head, dto);
            return dto;
        }

        private static void CopyHead(StocktakeListItemDto from, StocktakeListItemDto to)
        {
            foreach (var p in typeof(StocktakeListItemDto).GetProperties())
                p.SetValue(to, p.GetValue(from));
        }

        public async Task<StocktakeDetailDto> CreateStocktakeAsync(int actorUserId, CreateStocktakeRequest request, CancellationToken ct = default)
        {
            var title = (request.Title ?? "").Trim();
            if (title.Length < 3 || title.Length > 200)
                throw new ValidationException("Tên phiếu kiểm kho từ 3 đến 200 ký tự.");

            var q = _db.Inventories.AsNoTracking().Where(i => i.Product.IsActive);
            var scope = new List<string>();
            if (request.ProductIds is { Count: > 0 })
            {
                var ids = request.ProductIds.Distinct().ToList();
                q = q.Where(i => ids.Contains(i.ProductId));
                scope.Add($"{ids.Count} sản phẩm chọn tay");
            }
            else
            {
                if (request.CategoryId.HasValue)
                {
                    q = q.Where(i => i.Product.CategoryId == request.CategoryId);
                    scope.Add("Danh mục: " + await _db.Categories.Where(c => c.Id == request.CategoryId).Select(c => c.Name).FirstOrDefaultAsync(ct));
                }
                if (request.BrandId.HasValue)
                {
                    q = q.Where(i => i.Product.BrandId == request.BrandId);
                    scope.Add("Thương hiệu: " + await _db.Brands.Where(b => b.Id == request.BrandId).Select(b => b.Name).FirstOrDefaultAsync(ct));
                }
                if (!string.IsNullOrWhiteSpace(request.Location))
                {
                    var loc = request.Location.Trim();
                    q = q.Where(i => i.Location != null && i.Location.StartsWith(loc));
                    scope.Add("Vị trí: " + loc);
                }
                if (request.OnlyLowStock)
                {
                    q = q.Where(i => i.CurrentStock <= i.MinimumStock);
                    scope.Add("Chỉ hàng sắp hết/hết");
                }
                if (scope.Count == 0) scope.Add("Toàn bộ kho");
            }

            // Không cho một mặt hàng nằm trong hai phiếu đang mở (tránh cân bằng kho hai lần)
            var busy = _db.StocktakeItems.Where(i => i.Session.Status == StocktakeStatuses.Counting || i.Session.Status == StocktakeStatuses.Submitted)
                                         .Select(i => i.InventoryId);
            var skipped = await q.CountAsync(i => busy.Contains(i.Id), ct);
            q = q.Where(i => !busy.Contains(i.Id));

            var candidates = await q.OrderBy(i => i.Location).ThenBy(i => i.Product.Name)
                .Select(i => new { i.Id, i.ProductId, i.CurrentStock })
                .Take(MaxStocktakeItems + 1)
                .ToListAsync(ct);

            if (candidates.Count == 0)
                throw new ValidationException(skipped > 0
                    ? "Các sản phẩm trong phạm vi này đều đang nằm trong phiếu kiểm kho khác chưa hoàn tất."
                    : "Không có sản phẩm nào trong phạm vi đã chọn.");
            if (candidates.Count > MaxStocktakeItems)
                throw new ValidationException($"Phạm vi quá lớn (hơn {MaxStocktakeItems} sản phẩm). Hãy lọc theo danh mục, thương hiệu hoặc vị trí kho.");
            if (skipped > 0) scope.Add($"bỏ qua {skipped} SP đang ở phiếu khác");

            var scopeText = string.Join(" · ", scope);
            if (scopeText.Length > 300) scopeText = scopeText[..300];

            var now = DateTime.UtcNow;
            var vnToday = now.AddHours(7).Date;
            var prefix = $"KK{vnToday:yyMMdd}-";
            var seq = await _db.StocktakeSessions.CountAsync(s => s.Code.StartsWith(prefix), ct) + 1;

            var session = new StocktakeSession
            {
                Code = $"{prefix}{seq:00}",
                Title = title,
                Status = StocktakeStatuses.Counting,
                Scope = scopeText,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                CreatedByUserId = actorUserId,
                CreatedAt = now,
                Items = candidates.Select(c => new StocktakeItem
                {
                    InventoryId = c.Id,
                    ProductId = c.ProductId,
                    SystemQuantity = Math.Max(c.CurrentStock, 0)
                }).ToList()
            };
            _db.StocktakeSessions.Add(session);
            _audit.Add("Stocktake", session.Code, "CREATE", newValues: new { session.Code, session.Title, session.Scope, items = candidates.Count }, userId: actorUserId);
            await _db.SaveChangesAsync(ct);
            return await GetStocktakeAsync(session.Id, ct);
        }

        private async Task<StocktakeSession> LoadSessionAsync(int id, bool withItems, CancellationToken ct)
        {
            var q = _db.StocktakeSessions.AsQueryable();
            if (withItems) q = q.Include(s => s.Items);
            return await q.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Không tìm thấy phiếu kiểm kho.");
        }

        public async Task<StocktakeDetailDto> SaveCountsAsync(int actorUserId, int id, SaveStocktakeCountsRequest request, CancellationToken ct = default)
        {
            var session = await LoadSessionAsync(id, withItems: true, ct);
            if (session.Status != StocktakeStatuses.Counting)
                throw new ConflictException("Phiếu không còn ở trạng thái đang kiểm đếm.");

            var byId = session.Items.ToDictionary(i => i.Id);
            var now = DateTime.UtcNow;
            foreach (var input in request.Items ?? new())
            {
                if (!byId.TryGetValue(input.ItemId, out var item))
                    throw new ValidationException($"Dòng #{input.ItemId} không thuộc phiếu này.");
                if (input.CountedQuantity is < 0 or > 100000)
                    throw new ValidationException("Số đếm phải từ 0 đến 100000.");
                var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
                if (note is { Length: > 500 }) note = note[..500];

                if (item.CountedQuantity != input.CountedQuantity)
                {
                    item.CountedQuantity = input.CountedQuantity;
                    item.CountedByUserId = input.CountedQuantity.HasValue ? actorUserId : null;
                    item.CountedAt = input.CountedQuantity.HasValue ? now : null;
                }
                item.Note = note;
            }
            await _db.SaveChangesAsync(ct);
            return await GetStocktakeAsync(id, ct);
        }

        public async Task<StocktakeDetailDto> SubmitStocktakeAsync(int actorUserId, int id, CancellationToken ct = default)
        {
            var session = await LoadSessionAsync(id, withItems: true, ct);
            if (session.Status != StocktakeStatuses.Counting)
                throw new ConflictException("Chỉ gửi duyệt được phiếu đang kiểm đếm.");
            var missing = session.Items.Count(i => i.CountedQuantity == null);
            if (missing > 0)
                throw new ValidationException($"Còn {missing} sản phẩm chưa nhập số đếm.");

            session.Status = StocktakeStatuses.Submitted;
            session.SubmittedByUserId = actorUserId;
            session.SubmittedAt = DateTime.UtcNow;
            _audit.Add("Stocktake", session.Code, "SUBMIT", userId: actorUserId,
                newValues: new { discrepancies = session.Items.Count(i => i.CountedQuantity != i.SystemQuantity) });
            await _db.SaveChangesAsync(ct);
            return await GetStocktakeAsync(id, ct);
        }

        public async Task<StocktakeDetailDto> ApproveStocktakeAsync(int actorUserId, int id, ReviewStocktakeRequest request, CancellationToken ct = default)
        {
            var actor = await StockLedger.ActorNameAsync(_db, actorUserId, ct);
            var actorIsSuper = await _db.Users.AnyAsync(u => u.Id == actorUserId && u.Role.Code == RoleCodes.SuperAdmin, ct);

            var changed = await StockLedger.WithConcurrencyRetryAsync(_db, async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var session = await LoadSessionAsync(id, withItems: true, ct);
                if (session.Status != StocktakeStatuses.Submitted)
                    throw new ConflictException("Chỉ duyệt được phiếu đang chờ duyệt.");
                // Tách nhiệm vụ: người đếm/gửi không tự duyệt phiếu của mình
                if (!actorIsSuper && (session.SubmittedByUserId == actorUserId || session.Items.Any(i => i.CountedByUserId == actorUserId)))
                    throw new ForbiddenException("Người kiểm đếm không được tự duyệt phiếu của mình. Nhờ quản lý kho hoặc người khác duyệt.");

                var now = DateTime.UtcNow;
                var invIds = session.Items.Select(i => i.InventoryId).ToList();
                var inventories = await _db.Inventories.Include(i => i.Product).Include(i => i.Variant)
                    .Where(i => invIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);

                var result = new List<(int ProductId, int NewStock)>();
                foreach (var item in session.Items)
                {
                    var diff = item.CountedQuantity!.Value - item.SystemQuantity;
                    if (diff == 0 || !inventories.TryGetValue(item.InventoryId, out var inv))
                    {
                        item.AdjustedQuantity = 0;
                        continue;
                    }
                    // Áp chênh lệch lên tồn HIỆN TẠI để giữ nguyên các đơn bán/nhập phát sinh trong lúc kiểm
                    var applied = Math.Max(inv.CurrentStock + diff, 0) - inv.CurrentStock;
                    item.AdjustedQuantity = applied;
                    if (applied == 0) continue;
                    StockLedger.Apply(_db, inv, applied, InventoryTransactionType.Adjustment, inv.AverageCost,
                        StockLedger.RefStocktake, session.Id,
                        $"Kiểm kho {session.Code}: hệ thống {item.SystemQuantity}, đếm được {item.CountedQuantity}"
                        + (string.IsNullOrEmpty(item.Note) ? "" : $" — {item.Note}"),
                        actor, now);
                    result.Add((inv.ProductId, inv.CurrentStock));
                }

                session.Status = StocktakeStatuses.Approved;
                session.ReviewedByUserId = actorUserId;
                session.ReviewedAt = now;
                session.ReviewNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
                _audit.Add("Stocktake", session.Code, "APPROVE", userId: actorUserId,
                    newValues: new { adjustedLines = result.Count, units = session.Items.Sum(i => i.AdjustedQuantity ?? 0) });
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            });

            foreach (var (productId, stock) in changed)
                await NotifyAsync(productId, stock, ct);
            return await GetStocktakeAsync(id, ct);
        }

        public async Task<StocktakeDetailDto> RejectStocktakeAsync(int actorUserId, int id, ReviewStocktakeRequest request, CancellationToken ct = default)
        {
            var note = (request.Note ?? "").Trim();
            if (note.Length < 3)
                throw new ValidationException("Ghi rõ lý do trả lại để người kiểm đếm lại.");
            var session = await LoadSessionAsync(id, withItems: false, ct);
            if (session.Status != StocktakeStatuses.Submitted)
                throw new ConflictException("Chỉ trả lại được phiếu đang chờ duyệt.");

            session.Status = StocktakeStatuses.Counting;
            session.ReviewNote = note;
            session.ReviewedByUserId = actorUserId;
            session.ReviewedAt = DateTime.UtcNow;
            _audit.Add("Stocktake", session.Code, "REJECT", newValues: new { note }, userId: actorUserId);
            await _db.SaveChangesAsync(ct);
            return await GetStocktakeAsync(id, ct);
        }

        public async Task<StocktakeDetailDto> CancelStocktakeAsync(int actorUserId, int id, ReviewStocktakeRequest request, CancellationToken ct = default)
        {
            var session = await LoadSessionAsync(id, withItems: false, ct);
            if (session.Status is not (StocktakeStatuses.Counting or StocktakeStatuses.Submitted))
                throw new ConflictException("Phiếu đã hoàn tất hoặc đã hủy.");

            session.Status = StocktakeStatuses.Cancelled;
            session.ReviewNote = string.IsNullOrWhiteSpace(request.Note) ? session.ReviewNote : request.Note.Trim();
            session.ReviewedByUserId = actorUserId;
            session.ReviewedAt = DateTime.UtcNow;
            _audit.Add("Stocktake", session.Code, "CANCEL", newValues: new { note = request.Note }, userId: actorUserId);
            await _db.SaveChangesAsync(ct);
            return await GetStocktakeAsync(id, ct);
        }
    }

    public static class PurchaseStatuses
    {
        public const string Pending = "Pending";
        public const string Partial = "Partial";
        public const string Received = "Received";
        public const string Closed = "Closed";
        public const string Cancelled = "Cancelled";
    }
}
