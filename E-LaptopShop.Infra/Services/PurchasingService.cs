using System.Text.RegularExpressions;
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
    public class PurchasingService : IPurchasingService
    {
        private static readonly Regex EmailRx = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IAuditLogger _audit;
        private readonly IInventoryNotifier? _notifier;
        private readonly ILogger<PurchasingService> _logger;

        public PurchasingService(ApplicationDbContext db, IAuditLogger audit, ILogger<PurchasingService> logger,
            IInventoryNotifier? notifier = null)
        {
            _db = db;
            _audit = audit;
            _logger = logger;
            _notifier = notifier;
        }

        // ═══════════════════════════════ Nhà cung cấp ═══════════════════════════════

        private static IQueryable<SupplierDto> ProjectSupplier(IQueryable<Supplier> q) => q.Select(s => new SupplierDto
        {
            Id = s.Id,
            Name = s.Name,
            ContactName = s.ContactName,
            Email = s.Email,
            Phone = s.Phone,
            Address = s.Address,
            Website = s.Website,
            Notes = s.Notes,
            IsActive = s.IsActive,
            CreatedAt = s.CreatedAt,
            OrderCount = s.Orders.Count(o => o.Status != PurchaseStatuses.Cancelled),
            TotalPurchased = s.Orders.SelectMany(o => o.Items).Sum(i => (decimal?)(i.ReceivedQuantity * i.UnitCost)) ?? 0,
            LastOrderDate = s.Orders.Where(o => o.Status != PurchaseStatuses.Cancelled).Max(o => (DateTime?)o.OrderDate)
        });

        public async Task<List<SupplierDto>> GetSuppliersAsync(string? search, bool? active, CancellationToken ct = default)
        {
            var q = _db.Suppliers.AsNoTracking().AsQueryable();
            if (active.HasValue) q = q.Where(s => s.IsActive == active);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var t = search.Trim();
                q = q.Where(s => s.Name.Contains(t) || (s.ContactName != null && s.ContactName.Contains(t))
                              || (s.Phone != null && s.Phone.Contains(t)) || (s.Email != null && s.Email.Contains(t)));
            }
            return await ProjectSupplier(q.OrderByDescending(s => s.IsActive).ThenBy(s => s.Name)).ToListAsync(ct);
        }

        private async Task ValidateSupplierAsync(UpsertSupplierRequest r, int? id, CancellationToken ct)
        {
            r.Name = (r.Name ?? "").Trim();
            if (r.Name.Length is < 2 or > 200) throw new ValidationException("Tên nhà cung cấp từ 2 đến 200 ký tự.");
            r.Email = string.IsNullOrWhiteSpace(r.Email) ? null : r.Email.Trim();
            if (r.Email != null && (r.Email.Length > 100 || !EmailRx.IsMatch(r.Email))) throw new ValidationException("Email không hợp lệ.");
            r.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
            if (r.Phone is { Length: > 20 }) throw new ValidationException("Số điện thoại tối đa 20 ký tự.");
            r.ContactName = string.IsNullOrWhiteSpace(r.ContactName) ? null : r.ContactName.Trim();
            if (r.ContactName is { Length: > 100 }) throw new ValidationException("Người liên hệ tối đa 100 ký tự.");
            r.Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim();
            if (r.Address is { Length: > 500 }) throw new ValidationException("Địa chỉ tối đa 500 ký tự.");
            r.Website = string.IsNullOrWhiteSpace(r.Website) ? null : r.Website.Trim();
            if (r.Website is { Length: > 255 }) throw new ValidationException("Website tối đa 255 ký tự.");
            r.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
            if (r.Notes is { Length: > 1000 }) throw new ValidationException("Ghi chú tối đa 1000 ký tự.");

            if (await _db.Suppliers.AnyAsync(s => s.Name == r.Name && s.Id != (id ?? 0), ct))
                throw new ConflictException($"Đã có nhà cung cấp tên \"{r.Name}\".");
        }

        public async Task<SupplierDto> CreateSupplierAsync(UpsertSupplierRequest request, CancellationToken ct = default)
        {
            await ValidateSupplierAsync(request, null, ct);
            var s = new Supplier
            {
                Name = request.Name, ContactName = request.ContactName, Email = request.Email, Phone = request.Phone,
                Address = request.Address, Website = request.Website, Notes = request.Notes, IsActive = request.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            _db.Suppliers.Add(s);
            _audit.Add("Supplier", null, "CREATE", newValues: new { s.Name });
            await _db.SaveChangesAsync(ct);
            return await ProjectSupplier(_db.Suppliers.AsNoTracking().Where(x => x.Id == s.Id)).FirstAsync(ct);
        }

        public async Task<SupplierDto> UpdateSupplierAsync(int id, UpsertSupplierRequest request, CancellationToken ct = default)
        {
            var s = await _db.Suppliers.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Không tìm thấy nhà cung cấp.");
            await ValidateSupplierAsync(request, id, ct);
            var old = new { s.Name, s.IsActive };
            s.Name = request.Name; s.ContactName = request.ContactName; s.Email = request.Email; s.Phone = request.Phone;
            s.Address = request.Address; s.Website = request.Website; s.Notes = request.Notes; s.IsActive = request.IsActive;
            s.UpdatedAt = DateTime.UtcNow;
            _audit.Add("Supplier", id.ToString(), "UPDATE", old, new { s.Name, s.IsActive });
            await _db.SaveChangesAsync(ct);
            return await ProjectSupplier(_db.Suppliers.AsNoTracking().Where(x => x.Id == id)).FirstAsync(ct);
        }

        // ═══════════════════════════════ Phiếu nhập ═══════════════════════════════

        private static IQueryable<PurchaseOrderListItemDto> ProjectOrder(IQueryable<SupplierOrder> q) => q.Select(o => new PurchaseOrderListItemDto
        {
            Id = o.Id,
            PurchaseNumber = o.PurchaseNumber,
            SupplierId = o.SupplierId,
            SupplierName = o.Supplier.Name,
            OrderDate = o.OrderDate,
            ExpectedDate = o.DeliveryDate,
            Status = o.Status,
            TotalAmount = o.TotalAmount,
            ItemCount = o.Items.Count(),
            TotalQuantity = o.Items.Sum(i => (int?)i.Quantity) ?? 0,
            ReceivedQuantity = o.Items.Sum(i => (int?)i.ReceivedQuantity) ?? 0,
            CreatedBy = o.CreatedBy,
            Notes = o.Notes
        });

        public async Task<PagedResult<PurchaseOrderListItemDto>> GetPurchaseOrdersAsync(PurchaseOrderQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(query.Page, 1);
            var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

            var q = _db.SupplierOrders.AsNoTracking().AsQueryable();
            if (query.SupplierId.HasValue) q = q.Where(o => o.SupplierId == query.SupplierId);
            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                q = query.Status.Equals("open", StringComparison.OrdinalIgnoreCase)
                    ? q.Where(o => o.Status == PurchaseStatuses.Pending || o.Status == PurchaseStatuses.Partial)
                    : q.Where(o => o.Status == query.Status);
            }
            if (query.From.HasValue)
            {
                var start = VnTime.DayStartUtc(query.From.Value);
                q = q.Where(o => o.OrderDate >= start);
            }
            if (query.To.HasValue)
            {
                var end = VnTime.NextDayStartUtc(query.To.Value);
                q = q.Where(o => o.OrderDate < end);
            }
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim();
                q = q.Where(o => o.PurchaseNumber.Contains(s) || o.Supplier.Name.Contains(s)
                              || o.Items.Any(i => i.Product.Name.Contains(s)));
            }

            var total = await q.CountAsync(ct);
            var items = await ProjectOrder(q.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);
            return new PagedResult<PurchaseOrderListItemDto>(items, page, pageSize, total);
        }

        public async Task<PurchaseOrderDetailDto> GetPurchaseOrderAsync(int id, CancellationToken ct = default)
        {
            var head = await ProjectOrder(_db.SupplierOrders.AsNoTracking().Where(o => o.Id == id)).FirstOrDefaultAsync(ct)
                       ?? throw new NotFoundException("Không tìm thấy phiếu nhập.");
            var supplier = await _db.SupplierOrders.AsNoTracking().Where(o => o.Id == id)
                .Select(o => new { o.Supplier.Phone, o.Supplier.Email }).FirstAsync(ct);

            var items = await _db.SupplierOrderItems.AsNoTracking()
                .Where(i => i.SupplierOrderId == id)
                .OrderBy(i => i.Id)
                .Select(i => new PurchaseOrderItemDto
                {
                    Id = i.Id,
                    ProductId = i.ProductId,
                    ProductName = i.Product.Name,
                    ImageUrl = i.Product.ProductImages.OrderByDescending(p => p.IsMain).ThenBy(p => p.DisplayOrder)
                        .Select(p => p.ImageUrl).FirstOrDefault(),
                    Quantity = i.Quantity,
                    UnitCost = i.UnitCost,
                    TotalCost = i.TotalCost,
                    ReceivedQuantity = i.ReceivedQuantity,
                    RemainingQuantity = i.Quantity - i.ReceivedQuantity,
                    CurrentStock = i.Product.Inventories.OrderBy(v => v.Id).Select(v => v.CurrentStock).FirstOrDefault(),
                    Notes = i.Notes
                })
                .ToListAsync(ct);

            var movements = await _db.InventoryHistories.AsNoTracking()
                .Where(h => h.ReferenceType == StockLedger.RefSupplierOrder && h.ReferenceId == id)
                .Select(h => new { h.TransactionDate, h.CreatedBy, h.Notes, h.Quantity, ProductName = h.Inventory.Product.Name })
                .ToListAsync(ct);

            var receipts = movements
                .GroupBy(m => new { m.TransactionDate, m.CreatedBy, m.Notes })
                .OrderByDescending(g => g.Key.TransactionDate)
                .Select(g => new PurchaseReceiptDto
                {
                    ReceivedAt = g.Key.TransactionDate,
                    ReceivedBy = g.Key.CreatedBy,
                    Note = g.Key.Notes,
                    TotalQuantity = g.Sum(x => x.Quantity),
                    Lines = g.Select(x => new PurchaseReceiptLineDto { ProductName = x.ProductName, Quantity = x.Quantity }).ToList()
                })
                .ToList();

            var dto = new PurchaseOrderDetailDto
            {
                SupplierPhone = supplier.Phone,
                SupplierEmail = supplier.Email,
                Items = items,
                Receipts = receipts
            };
            foreach (var p in typeof(PurchaseOrderListItemDto).GetProperties())
                p.SetValue(dto, p.GetValue(head));
            return dto;
        }

        private async Task<List<SupplierOrderItem>> BuildLinesAsync(UpsertPurchaseOrderRequest request, CancellationToken ct)
        {
            if (request.Items == null || request.Items.Count == 0)
                throw new ValidationException("Phiếu nhập cần ít nhất một sản phẩm.");
            if (request.Items.Count > 200)
                throw new ValidationException("Một phiếu nhập tối đa 200 dòng.");

            var dup = request.Items.GroupBy(i => i.ProductId).FirstOrDefault(g => g.Count() > 1);
            if (dup != null)
                throw new ValidationException($"Sản phẩm #{dup.Key} bị lặp; gộp thành một dòng.");

            var ids = request.Items.Select(i => i.ProductId).ToList();
            var existing = await _db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);
            var missing = ids.Except(existing).ToList();
            if (missing.Count > 0)
                throw new ValidationException($"Không tìm thấy sản phẩm: {string.Join(", ", missing)}.");

            return request.Items.Select(i =>
            {
                if (i.Quantity is < 1 or > 10000) throw new ValidationException("Số lượng mỗi dòng từ 1 đến 10000.");
                if (i.UnitCost < 0 || i.UnitCost > 1_000_000_000) throw new ValidationException("Đơn giá nhập không hợp lệ.");
                var note = string.IsNullOrWhiteSpace(i.Notes) ? null : i.Notes.Trim();
                return new SupplierOrderItem
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity,
                    UnitCost = Math.Round(i.UnitCost, 0),
                    TotalCost = Math.Round(i.UnitCost, 0) * i.Quantity,
                    Notes = note is { Length: > 500 } ? note[..500] : note
                };
            }).ToList();
        }

        private async Task<Supplier> RequireActiveSupplierAsync(int supplierId, CancellationToken ct)
        {
            var s = await _db.Suppliers.FirstOrDefaultAsync(x => x.Id == supplierId, ct)
                    ?? throw new ValidationException("Nhà cung cấp không tồn tại.");
            if (!s.IsActive) throw new ValidationException($"Nhà cung cấp \"{s.Name}\" đã ngừng hợp tác.");
            return s;
        }

        public async Task<PurchaseOrderDetailDto> CreatePurchaseOrderAsync(int actorUserId, UpsertPurchaseOrderRequest request, CancellationToken ct = default)
        {
            await RequireActiveSupplierAsync(request.SupplierId, ct);
            var lines = await BuildLinesAsync(request, ct);
            var actor = await StockLedger.ActorNameAsync(_db, actorUserId, ct);

            var now = DateTime.UtcNow;
            var prefix = $"PN{now.AddHours(7):yyMMdd}-";
            var seq = await _db.SupplierOrders.CountAsync(o => o.PurchaseNumber.StartsWith(prefix), ct) + 1;

            var order = new SupplierOrder
            {
                PurchaseNumber = $"{prefix}{seq:000}",
                SupplierId = request.SupplierId,
                OrderDate = now,
                DeliveryDate = request.ExpectedDate,
                Status = PurchaseStatuses.Pending,
                Notes = TrimNotes(request.Notes),
                CreatedAt = now,
                CreatedBy = actor,
                Items = lines,
                TotalAmount = lines.Sum(l => l.TotalCost)
            };
            _db.SupplierOrders.Add(order);
            _audit.Add("SupplierOrder", order.PurchaseNumber, "CREATE", userId: actorUserId,
                newValues: new { order.SupplierId, order.TotalAmount, lines = lines.Count });
            await _db.SaveChangesAsync(ct);
            return await GetPurchaseOrderAsync(order.Id, ct);
        }

        public async Task<PurchaseOrderDetailDto> UpdatePurchaseOrderAsync(int actorUserId, int id, UpsertPurchaseOrderRequest request, CancellationToken ct = default)
        {
            var order = await _db.SupplierOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct)
                        ?? throw new NotFoundException("Không tìm thấy phiếu nhập.");
            if (order.Status != PurchaseStatuses.Pending || order.Items.Any(i => i.ReceivedQuantity > 0))
                throw new ConflictException("Chỉ sửa được phiếu chưa nhận hàng.");

            if (order.SupplierId != request.SupplierId) await RequireActiveSupplierAsync(request.SupplierId, ct);
            var lines = await BuildLinesAsync(request, ct);

            var old = new { order.SupplierId, order.TotalAmount, lines = order.Items.Count };
            _db.SupplierOrderItems.RemoveRange(order.Items);
            order.Items = lines;
            order.SupplierId = request.SupplierId;
            order.DeliveryDate = request.ExpectedDate;
            order.Notes = TrimNotes(request.Notes);
            order.TotalAmount = lines.Sum(l => l.TotalCost);
            order.UpdatedAt = DateTime.UtcNow;
            _audit.Add("SupplierOrder", order.PurchaseNumber, "UPDATE", old,
                new { order.SupplierId, order.TotalAmount, lines = lines.Count }, actorUserId);
            await _db.SaveChangesAsync(ct);
            return await GetPurchaseOrderAsync(id, ct);
        }

        public async Task<PurchaseOrderDetailDto> ReceiveAsync(int actorUserId, int id, ReceivePurchaseOrderRequest request, CancellationToken ct = default)
        {
            var lines = (request.Items ?? new()).Where(l => l.Quantity != 0).ToList();
            if (lines.Count == 0) throw new ValidationException("Nhập số lượng thực nhận cho ít nhất một dòng.");
            if (lines.Any(l => l.Quantity < 0)) throw new ValidationException("Số lượng nhận không được âm.");
            if (lines.GroupBy(l => l.ItemId).Any(g => g.Count() > 1)) throw new ValidationException("Một dòng bị nhập hai lần.");

            var actor = await StockLedger.ActorNameAsync(_db, actorUserId, ct);
            var note = TrimNotes(request.Note);

            var changed = await StockLedger.WithConcurrencyRetryAsync(_db, async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var order = await _db.SupplierOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct)
                            ?? throw new NotFoundException("Không tìm thấy phiếu nhập.");
                if (order.Status is not (PurchaseStatuses.Pending or PurchaseStatuses.Partial))
                    throw new ConflictException("Phiếu đã hoàn tất, đã đóng hoặc đã hủy.");

                var byId = order.Items.ToDictionary(i => i.Id);
                var now = DateTime.UtcNow;
                var result = new List<(int ProductId, int NewStock)>();
                foreach (var line in lines)
                {
                    if (!byId.TryGetValue(line.ItemId, out var item))
                        throw new ValidationException($"Dòng #{line.ItemId} không thuộc phiếu này.");
                    var remaining = item.Quantity - item.ReceivedQuantity;
                    if (line.Quantity > remaining)
                        throw new ValidationException($"Dòng #{line.ItemId}: chỉ còn {remaining} chưa nhận, không thể nhận {line.Quantity}.");

                    var inv = await StockLedger.GetOrCreateAsync(_db, item.ProductId, ct);
                    StockLedger.Apply(_db, inv, line.Quantity, InventoryTransactionType.Purchase, item.UnitCost,
                        StockLedger.RefSupplierOrder, order.Id,
                        $"Nhận hàng {order.PurchaseNumber}" + (note == null ? "" : $" — {note}"),
                        actor, now, updateAverageCost: true);
                    item.ReceivedQuantity += line.Quantity;
                    result.Add((item.ProductId, inv.CurrentStock));
                }

                var before = order.Status;
                order.Status = order.Items.All(i => i.ReceivedQuantity >= i.Quantity) ? PurchaseStatuses.Received : PurchaseStatuses.Partial;
                order.UpdatedAt = now;
                _audit.Add("SupplierOrder", order.PurchaseNumber, "RECEIVE", new { status = before },
                    new { status = order.Status, units = lines.Sum(l => l.Quantity), lines = lines.Count }, actorUserId);
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            });

            foreach (var (productId, stock) in changed)
            {
                if (_notifier == null) break;
                try { await _notifier.InventoryUpdatedAsync(productId, stock, ct); }
                catch (Exception ex) { _logger.LogWarning(ex, "SignalR push failed for product {ProductId}", productId); }
            }
            return await GetPurchaseOrderAsync(id, ct);
        }

        public async Task<PurchaseOrderDetailDto> CancelOrCloseAsync(int actorUserId, int id, string? reason, CancellationToken ct = default)
        {
            var order = await _db.SupplierOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct)
                        ?? throw new NotFoundException("Không tìm thấy phiếu nhập.");
            var receivedAny = order.Items.Any(i => i.ReceivedQuantity > 0);
            var before = order.Status;
            order.Status = order.Status switch
            {
                PurchaseStatuses.Pending when !receivedAny => PurchaseStatuses.Cancelled,
                PurchaseStatuses.Pending or PurchaseStatuses.Partial => PurchaseStatuses.Closed,
                _ => throw new ConflictException("Phiếu đã hoàn tất, đã đóng hoặc đã hủy.")
            };
            var r = TrimNotes(reason);
            if (r != null)
                order.Notes = TrimNotes(string.IsNullOrEmpty(order.Notes) ? $"[{order.Status}] {r}" : $"{order.Notes}\n[{order.Status}] {r}");
            order.UpdatedAt = DateTime.UtcNow;
            _audit.Add("SupplierOrder", order.PurchaseNumber, order.Status == PurchaseStatuses.Cancelled ? "CANCEL" : "CLOSE",
                new { status = before }, new { status = order.Status, reason = r }, actorUserId);
            await _db.SaveChangesAsync(ct);
            return await GetPurchaseOrderAsync(id, ct);
        }

        private static string? TrimNotes(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            return s.Length > 1000 ? s[..1000] : s;
        }
    }
}
