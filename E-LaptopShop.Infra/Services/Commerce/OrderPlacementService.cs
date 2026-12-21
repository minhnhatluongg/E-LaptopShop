using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services.Commerce
{
    /// <summary>
    /// Đặt hàng và hoàn kho nguyên tử. Nguồn tồn duy nhất: Inventories (một dòng cho mỗi đơn vị bán).
    /// - Trừ kho bằng UPDATE có điều kiện (CurrentStock >= qty) trong cùng transaction với đơn → không âm kho,
    ///   hai đơn tranh đơn vị cuối thì một đơn nhận lỗi 409 và không có gì được ghi.
    /// - Hoàn kho đọc sổ kho của đơn (InventoryHistories, ReferenceType = 'Order') và chỉ hoàn phần net còn âm,
    ///   dưới khóa UPDLOCK trên dòng đơn → gọi lại hay gọi đồng thời cũng không hoàn hai lần.
    /// </summary>
    public sealed class OrderPlacementService : IOrderPlacementService
    {
        private const string RefOrder = "Order";
        private const int MaxLineQuantity = 999;

        private readonly ApplicationDbContext _db;
        private readonly ISellableUnitResolver _resolver;
        private readonly ICouponService _coupons;
        private readonly ILoyaltyService _loyalty;
        private readonly IProductGiftService _gifts;
        private readonly IWalletService _wallet;
        private readonly IEnumerable<IInventoryNotifier> _notifiers;
        private readonly ILogger<OrderPlacementService> _logger;

        public OrderPlacementService(ApplicationDbContext db, ISellableUnitResolver resolver, ICouponService coupons,
            ILoyaltyService loyalty, IProductGiftService gifts, IWalletService wallet,
            IEnumerable<IInventoryNotifier> notifiers, ILogger<OrderPlacementService> logger)
        {
            _db = db; _resolver = resolver; _coupons = coupons; _loyalty = loyalty; _gifts = gifts;
            _wallet = wallet; _notifiers = notifiers; _logger = logger;
        }

        private sealed class StockRow
        {
            public int CurrentStock { get; set; }
            public decimal AverageCost { get; set; }
            public int ProductId { get; set; }
            public int? VariantId { get; set; }
        }

        private sealed class PlannedLine
        {
            public SellableUnit Unit { get; init; } = null!;
            public int Quantity { get; init; }
            public decimal UnitPrice { get; init; }
            public bool IsGift { get; init; }
            public string? Note { get; init; }
            public OrderItem? Item { get; set; }
        }

        // ─────────────────────────────────────────────────────────────── Đặt hàng

        public async Task<OrderPlacementResult> PlaceAsync(OrderPlacementRequest r, CancellationToken ct = default)
        {
            var key = NormalizeKey(r.IdempotencyKey);
            if (key != null && await FindByKeyAsync(r.UserId, key, ct) is int replay)
                return new OrderPlacementResult(replay, true);

            // 1. Dòng hàng
            var cartItemIds = new List<int>();
            List<(int ProductId, int? VariantId, int Quantity)> raw;
            if (r.FromCart)
            {
                if (r.UserId is not int uid) throw new ValidationException("Khách chưa đăng nhập không có giỏ trên server.");
                var cartLines = await _db.ShoppingCartItems.AsNoTracking()
                    .Where(i => i.ShoppingCart.UserId == uid)
                    .Select(i => new { i.Id, i.ProductId, i.VariantId, i.Quantity })
                    .ToListAsync(ct);
                if (cartLines.Count == 0) throw new BusinessRuleException("EmptyCart", "Giỏ hàng trống.");
                cartItemIds = cartLines.Select(i => i.Id).ToList();
                raw = cartLines.Select(i => (i.ProductId, i.VariantId, i.Quantity)).ToList();
            }
            else
            {
                raw = r.Lines.Select(l => (l.ProductId, l.VariantId, l.Quantity)).ToList();
            }
            if (raw.Count == 0) throw new BusinessRuleException("EmptyOrder", "Không có sản phẩm nào trong đơn hàng.");
            if (raw.Any(l => l.Quantity < 1 || l.Quantity > MaxLineQuantity))
                throw new ValidationException($"Số lượng mỗi dòng phải từ 1 đến {MaxLineQuantity}.");

            // 2. Xác thực đơn vị bán, giá server
            var resolved = await _resolver.TryResolveManyAsync(raw.Select(l => (l.ProductId, l.VariantId)), ct);
            var errors = resolved.Values.Where(x => x.Unit == null).Select(x => x.Error!).Distinct().ToList();
            if (errors.Count > 0)
                throw new BusinessRuleException("NotPurchasable", string.Join(" ", errors) + " Vui lòng cập nhật giỏ hàng.",
                    new { errors });

            var mainLines = raw
                .GroupBy(l => (resolved[(l.ProductId, l.VariantId)].Unit!.ProductId, resolved[(l.ProductId, l.VariantId)].Unit!.VariantId))
                .Select(g =>
                {
                    var unit = resolved[(g.First().ProductId, g.First().VariantId)].Unit!;
                    return new PlannedLine { Unit = unit, Quantity = g.Sum(x => x.Quantity), UnitPrice = unit.FinalPrice };
                })
                .ToList();
            foreach (var line in mainLines.Where(l => l.Quantity > l.Unit.Available))
                throw new ConflictException(
                    $"Sản phẩm \"{Label(line.Unit)}\" chỉ còn {line.Unit.Available} — vui lòng giảm số lượng.",
                    new { line.Unit.ProductId, line.Unit.VariantId, line.Unit.Available }, "OUT_OF_STOCK");

            // 3. Quà tặng kèm (best-effort: hết quà thì vẫn đặt được, ghi chú lại)
            var giftLines = new List<PlannedLine>();
            foreach (var main in mainLines)
            {
                var gifts = await _gifts.GetByProductIdAsync(main.Unit.ProductId, ct);
                foreach (var g in gifts.Where(g => g.IsActive && g.GiftProductId > 0 && g.Quantity > 0))
                {
                    var giftUnit = await _resolver.TryResolveManyAsync(new[] { (g.GiftProductId, (int?)null) }, ct);
                    var gu = giftUnit[(g.GiftProductId, null)].Unit;
                    if (gu == null) continue;
                    giftLines.Add(new PlannedLine
                    {
                        Unit = gu, Quantity = g.Quantity * main.Quantity, UnitPrice = g.GiftPrice, IsGift = true,
                        Note = $"🎁 Quà tặng kèm SP #{main.Unit.ProductId} ({main.Unit.ProductName})"
                               + (string.IsNullOrWhiteSpace(g.Note) ? "" : $" · {g.Note}"),
                    });
                }
            }

            // 4. Tổng tiền — giữ quy tắc cũ: thành viên có mã giảm giá, hạng thành viên, VAT 10%, phí ship;
            //    khách vãng lai: chỉ tạm tính (như luồng guest cũ), mã giảm giá chỉ được lưu lại.
            var subTotal = mainLines.Sum(l => l.UnitPrice * l.Quantity) + giftLines.Sum(l => l.UnitPrice * l.Quantity);
            decimal discount = 0, tax = 0, shipping = 0;
            string? appliedCode = null;
            var isMember = r.UserId.HasValue;
            if (isMember)
            {
                var uid = r.UserId!.Value;
                if (!string.IsNullOrWhiteSpace(r.DiscountCode))
                {
                    try
                    {
                        discount = (await _coupons.ValidateAsync(r.DiscountCode, subTotal, uid, ct)).DiscountAmount;
                        appliedCode = r.DiscountCode.Trim().ToUpperInvariant();
                    }
                    catch (AppException ex)
                    {
                        throw new BusinessRuleException("InvalidCoupon", $"Mã giảm giá không hợp lệ: {ex.Message}");
                    }
                }
                var tierPercent = await _loyalty.GetTierDiscountPercentAsync(uid, ct);
                if (tierPercent > 0) discount += Math.Round(subTotal * tierPercent / 100m, 0);
                if (discount > subTotal) discount = subTotal;
                tax = (subTotal - discount) * 0.1m;
                shipping = ResolveShippingFee(r.ShippingMethod, subTotal);
            }
            var total = subTotal - discount + tax + shipping;

            var isWallet = string.Equals(r.PaymentMethod?.Trim(), "wallet", StringComparison.OrdinalIgnoreCase);
            if (isWallet)
            {
                if (!isMember) throw new ValidationException("Thanh toán ví cần đăng nhập.");
                var wallet = await _wallet.GetMyWalletAsync(r.UserId!.Value, ct);
                if (wallet.Balance < total)
                    throw new BusinessRuleException("InsufficientBalance",
                        $"Số dư ví ({wallet.Balance:N0}đ) không đủ để thanh toán đơn hàng ({total:N0}đ).");
            }

            // 5. Transaction: đơn + dòng + trừ kho + mã giảm giá + xóa giỏ
            var now = DateTime.UtcNow;
            var orderNumber = isMember
                ? $"ORD{now:yyyyMMddHHmm}{System.Security.Cryptography.RandomNumberGenerator.GetInt32(10000, 99999):D5}"
                : $"GUEST-{now:yyyyMMddHHmmss}-{System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000, 9999)}";
            var actor = isMember ? r.UserId!.Value.ToString() : "guest";
            var changedProducts = new HashSet<int>();
            Order order;

            await using (var tx = await _db.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    order = new Order
                    {
                        OrderNumber = orderNumber,
                        UserId = r.UserId,
                        ShippingAddressId = r.ShippingAddressId,
                        OrderDate = now,
                        Status = OrderStatus.Pending.ToString(),
                        SubTotal = subTotal,
                        DiscountAmount = discount,
                        DiscountCode = isMember ? appliedCode : r.DiscountCode,
                        TaxAmount = tax,
                        ShippingFee = shipping,
                        TotalAmount = total,
                        ShippingMethod = r.ShippingMethod,
                        PaymentMethod = r.PaymentMethod ?? "COD",
                        IsPaid = false,
                        Notes = r.Notes,
                        IdempotencyKey = key,
                        CreatedAt = now,
                        CreatedBy = isMember ? r.UserId!.Value.ToString() : "guest",
                    };
                    foreach (var line in mainLines.Concat(giftLines))
                    {
                        line.Item = new OrderItem
                        {
                            ProductId = line.Unit.ProductId,
                            VariantId = line.Unit.VariantId,
                            ProductName = Truncate(line.Unit.ProductName, 200),
                            VariantName = Truncate(line.Unit.VariantName, 200),
                            SKU = line.Unit.Sku,
                            Quantity = line.Quantity,
                            UnitPrice = line.UnitPrice,
                            ListPrice = line.IsGift ? line.Unit.FinalPrice : line.Unit.ListPrice,
                            SubTotal = line.UnitPrice * line.Quantity,
                            DiscountAmount = 0,
                            DiscountPercent = line.IsGift ? 0 : Application.Common.Catalog.CatalogPricing.DisplayDiscountPercent(line.Unit.ListPrice, line.UnitPrice),
                            Status = OrderItemStatus.Pending.ToString(),
                            Notes = line.Note,
                        };
                        order.OrderItems.Add(line.Item);
                    }
                    _db.Orders.Add(order);
                    await _db.SaveChangesAsync(ct);

                    // Khóa dòng kho theo thứ tự Id để tránh deadlock giữa các đơn
                    var units = new List<(PlannedLine Line, int InventoryId)>();
                    foreach (var line in mainLines.Concat(giftLines))
                        units.Add((line, await EnsureInventoryRowAsync(line.Unit, ct)));

                    foreach (var (line, invId) in units.OrderBy(u => u.InventoryId).ThenBy(u => u.Line.IsGift))
                    {
                        var row = await TryDeductAsync(invId, line.Quantity, ct);
                        if (row == null)
                        {
                            if (line.IsGift)
                            {
                                line.Item!.Notes = Truncate(line.Item.Notes + " · Tạm hết quà, cửa hàng sẽ liên hệ bổ sung.", 500);
                                continue;
                            }
                            var left = await _db.Inventories.AsNoTracking().Where(i => i.Id == invId)
                                .Select(i => i.CurrentStock).FirstOrDefaultAsync(ct);
                            throw new ConflictException(
                                $"Sản phẩm \"{Label(line.Unit)}\" vừa hết hàng — chỉ còn {left}. Vui lòng cập nhật giỏ hàng.",
                                new { line.Unit.ProductId, line.Unit.VariantId, Available = left }, "OUT_OF_STOCK");
                        }
                        line.Item!.CostPrice = row.AverageCost;
                        changedProducts.Add(row.ProductId);
                        _db.InventoryHistories.Add(new InventoryHistory
                        {
                            InventoryId = invId,
                            TransactionType = InventoryTransactionType.Sale.ToString(),
                            Quantity = -line.Quantity,
                            UnitCost = row.AverageCost,
                            TransactionDate = now,
                            ReferenceType = RefOrder,
                            ReferenceId = order.Id,
                            Notes = line.IsGift ? $"Quà kèm đơn #{orderNumber}" : $"Đặt hàng #{orderNumber}",
                            CreatedBy = actor,
                        });
                    }
                    await SyncMirrorsAsync(changedProducts, ct);

                    if (isMember && appliedCode != null)
                        await _coupons.RedeemAsync(appliedCode, subTotal, r.UserId!.Value, order.Id, ct);

                    if (cartItemIds.Count > 0)
                        await _db.ShoppingCartItems.Where(i => cartItemIds.Contains(i.Id)).ExecuteDeleteAsync(ct);

                    await _db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
                catch (DbUpdateException ex) when (key != null && IsUniqueViolation(ex))
                {
                    await tx.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    if (await FindByKeyAsync(r.UserId, key, ct) is int existing)
                        return new OrderPlacementResult(existing, true);
                    throw;
                }
                catch (SqlException ex) when (ex.Number == 1205)
                {
                    await tx.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    throw new ConflictException("Hệ thống đang xử lý nhiều đơn cùng lúc, vui lòng thử lại.", code: "DEADLOCK");
                }
                catch
                {
                    await tx.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    throw;
                }
            }

            _logger.LogInformation("[Order] Placed #{OrderNumber} Id={OrderId} User={UserId} Lines={Lines} Total={Total}",
                orderNumber, order.Id, r.UserId, mainLines.Count + giftLines.Count, total);
            await NotifyAsync(changedProducts, ct);

            // 6. Thanh toán ví sau khi đơn đã ghi; lỗi thì hủy đơn và hoàn kho (idempotent)
            if (isWallet)
            {
                try
                {
                    await _wallet.PayAsync(r.UserId!.Value, total, order.Id, ct);
                    await _db.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
                        .SetProperty(o => o.IsPaid, true).SetProperty(o => o.UpdatedAt, DateTime.UtcNow), ct);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Order] Wallet payment failed for #{OrderNumber} — cancelling", orderNumber);
                    _db.ChangeTracker.Clear();
                    await CancelAndReleaseAsync(order.Id, new[] { OrderStatus.Pending.ToString() }, "system",
                        "Thanh toán ví thất bại", $"Hoàn kho — thanh toán ví thất bại #{orderNumber}",
                        "Thanh toán ví thất bại", CancellationToken.None);
                    throw new BusinessRuleException("WalletPaymentFailed", $"Thanh toán ví thất bại: {ex.Message}");
                }
            }
            return new OrderPlacementResult(order.Id, false);
        }

        // ─────────────────────────────────────────────────────────────── Trạng thái

        public async Task<bool> TryTransitionStatusAsync(int orderId, IReadOnlyCollection<string> fromStatuses, string toStatus,
            string? updatedBy, CancellationToken ct = default, string? appendNote = null)
        {
            var from = fromStatuses.ToList();
            var note = string.IsNullOrWhiteSpace(appendNote) ? null : appendNote.Trim();
            var n = await _db.Orders
                .Where(o => o.Id == orderId && from.Contains(o.Status))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, toStatus)
                    .SetProperty(o => o.UpdatedAt, DateTime.UtcNow)
                    .SetProperty(o => o.UpdatedBy, o => updatedBy ?? o.UpdatedBy)
                    .SetProperty(o => o.Notes, o => note == null ? o.Notes
                        : o.Notes == null || o.Notes == "" ? note : o.Notes + "\n" + note), ct);

            // ExecuteUpdate bỏ qua change tracker: nạp lại bản đang theo dõi để các bước sau không ghi đè giá trị cũ
            foreach (var entry in _db.ChangeTracker.Entries<Order>().Where(e => e.Entity.Id == orderId).ToList())
                await entry.ReloadAsync(ct);
            return n == 1;
        }

        // ─────────────────────────────────────────────────────────────── Hoàn kho

        public async Task<int> ReleaseOrderStockAsync(int orderId, string note, string actor, CancellationToken ct = default)
        {
            var ownsTx = _db.Database.CurrentTransaction == null;
            var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
            (int Restored, HashSet<int> Changed) res;
            try
            {
                res = await ReleaseCoreAsync(orderId, note, actor, ct);
                if (tx != null) await tx.CommitAsync(ct);
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync(CancellationToken.None);
                throw;
            }
            finally
            {
                if (tx != null) await tx.DisposeAsync();
            }
            if (ownsTx) await NotifyAsync(res.Changed, ct);
            return res.Restored;
        }

        public async Task<bool> CancelAndReleaseAsync(int orderId, IReadOnlyCollection<string> fromStatuses, string actor,
            string? appendNote, string releaseNote, string? cancelReason = null, CancellationToken ct = default)
        {
            HashSet<int> changed;
            await using (var tx = await _db.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    if (!await TryTransitionStatusAsync(orderId, fromStatuses, OrderStatus.Cancelled.ToString(), actor, ct, appendNote))
                    {
                        await tx.RollbackAsync(CancellationToken.None);
                        return false;
                    }
                    if (!string.IsNullOrWhiteSpace(cancelReason))
                    {
                        var reason = Truncate(cancelReason.Trim(), 500);
                        await _db.Orders.Where(o => o.Id == orderId)
                            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CancelReason, reason), ct);
                    }
                    (_, changed) = await ReleaseCoreAsync(orderId, releaseNote, actor, ct);
                    await tx.CommitAsync(ct);
                }
                catch
                {
                    await tx.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    throw;
                }
            }
            foreach (var entry in _db.ChangeTracker.Entries<Order>().Where(e => e.Entity.Id == orderId).ToList())
                await entry.ReloadAsync(ct);
            await NotifyAsync(changed, ct);
            return true;
        }

        /// <summary>Phần lõi hoàn kho, chạy trong transaction có sẵn.</summary>
        private async Task<(int Restored, HashSet<int> Changed)> ReleaseCoreAsync(int orderId, string note, string actor, CancellationToken ct)
        {
            var changed = new HashSet<int>();
            var restored = 0;

            // Khóa dòng đơn: các lần hoàn đồng thời xếp hàng, lần sau thấy net = 0
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP (1) Id FROM dbo.Orders WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE Id = {orderId}", ct);

            var nets = await _db.InventoryHistories.AsNoTracking()
                .Where(h => h.ReferenceType == RefOrder && h.ReferenceId == orderId)
                .GroupBy(h => h.InventoryId)
                .Select(g => new { InventoryId = g.Key, Net = g.Sum(h => h.Quantity) })
                .Where(x => x.Net < 0)
                .OrderBy(x => x.InventoryId)
                .ToListAsync(ct);

            var now = DateTime.UtcNow;
            foreach (var n in nets)
            {
                var qty = -n.Net;
                var rows = await _db.Database.SqlQuery<StockRow>($"""
                    UPDATE dbo.Inventories
                    SET CurrentStock = CurrentStock + {qty},
                        LastUpdated = GETUTCDATE(),
                        Status = CASE WHEN Status = 5 THEN 5
                                      WHEN CurrentStock + {qty} <= 0 THEN 3
                                      WHEN CurrentStock + {qty} <= MinimumStock THEN 2
                                      ELSE 1 END
                    OUTPUT inserted.CurrentStock, inserted.AverageCost, inserted.ProductId, inserted.VariantId
                    WHERE Id = {n.InventoryId}
                    """).ToListAsync(ct);
                if (rows.Count == 0) continue;
                changed.Add(rows[0].ProductId);
                restored += qty;
                _db.InventoryHistories.Add(new InventoryHistory
                {
                    InventoryId = n.InventoryId,
                    TransactionType = InventoryTransactionType.Return.ToString(),
                    Quantity = qty,
                    UnitCost = rows[0].AverageCost,
                    TransactionDate = now,
                    ReferenceType = RefOrder,
                    ReferenceId = orderId,
                    Notes = Truncate(note, 500),
                    CreatedBy = Truncate(actor, 100),
                });
            }
            await SyncMirrorsAsync(changed, ct);
            await _db.SaveChangesAsync(ct);
            if (restored > 0)
                _logger.LogInformation("[Order] Released {Qty} unit(s) of order {OrderId}", restored, orderId);
            return (restored, changed);
        }

        // ─────────────────────────────────────────────────────────────── Helpers

        private async Task<StockRow?> TryDeductAsync(int inventoryId, int qty, CancellationToken ct)
        {
            var rows = await _db.Database.SqlQuery<StockRow>($"""
                UPDATE dbo.Inventories
                SET CurrentStock = CurrentStock - {qty},
                    LastUpdated = GETUTCDATE(),
                    Status = CASE WHEN CurrentStock - {qty} <= 0 THEN 3
                                  WHEN CurrentStock - {qty} <= MinimumStock THEN 2
                                  ELSE 1 END
                OUTPUT inserted.CurrentStock, inserted.AverageCost, inserted.ProductId, inserted.VariantId
                WHERE Id = {inventoryId} AND CurrentStock >= {qty} AND Status <> 5
                """).ToListAsync(ct);
            return rows.Count == 1 ? rows[0] : null;
        }

        /// <summary>Lấy Id dòng tồn của đơn vị bán; tạo nếu chưa có (từ bản sao cũ Products.InStock / StockQuantity).</summary>
        private async Task<int> EnsureInventoryRowAsync(SellableUnit unit, CancellationToken ct)
        {
            var id = await FindInventoryIdAsync(unit, ct);
            if (id != null) return id.Value;

            var opening = unit.VariantId is int vid
                ? await _db.ProductVariants.Where(v => v.Id == vid).Select(v => v.StockQuantity).FirstOrDefaultAsync(ct)
                : await _db.Products.Where(p => p.Id == unit.ProductId).Select(p => p.InStock ?? 0).FirstOrDefaultAsync(ct);
            opening = Math.Max(opening, 0);
            try
            {
                // Savepoint để lỗi trùng (tạo đồng thời) không hủy transaction của đơn
                await _db.Database.ExecuteSqlInterpolatedAsync($"SAVE TRANSACTION inv_row;", ct);
                await _db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO dbo.Inventories (ProductId, VariantId, CurrentStock, MinimumStock, ReorderPoint, AverageCost, LastPurchasePrice, LastUpdated, Status)
                    VALUES ({unit.ProductId}, {unit.VariantId}, {opening}, 5, 10, 0, 0, GETUTCDATE(),
                            {(opening <= 0 ? 3 : opening <= 5 ? 2 : 1)})
                    """, ct);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($"ROLLBACK TRANSACTION inv_row;", ct);
            }
            return await FindInventoryIdAsync(unit, ct)
                   ?? throw new InvalidOperationException($"Không tạo được dòng tồn cho sản phẩm #{unit.ProductId}.");
        }

        private Task<int?> FindInventoryIdAsync(SellableUnit unit, CancellationToken ct) =>
            unit.VariantId is int vid
                ? _db.Inventories.Where(i => i.VariantId == vid).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct)
                : _db.Inventories.Where(i => i.ProductId == unit.ProductId && i.VariantId == null)
                    .OrderBy(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);

        /// <summary>Đồng bộ bản sao: Products.InStock = tổng tồn; ProductVariants.StockQuantity = tồn của biến thể.</summary>
        private async Task SyncMirrorsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct)
        {
            if (productIds.Count == 0) return;
            var ids = string.Join(",", productIds.Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
#pragma warning disable EF1002 // chỉ ghép danh sách số nguyên do server tạo
            await _db.Database.ExecuteSqlRawAsync($"""
                -- Sản phẩm có tồn theo biến thể: tổng các dòng biến thể (dòng cấp sản phẩm cũ không còn bán);
                -- sản phẩm không biến thể: dòng cấp sản phẩm.
                UPDATE p SET InStock = s.Total
                FROM dbo.Products p
                JOIN (SELECT ProductId,
                             CASE WHEN COUNT(VariantId) > 0 THEN SUM(CASE WHEN VariantId IS NOT NULL THEN CurrentStock ELSE 0 END)
                                  ELSE SUM(CurrentStock) END AS Total
                      FROM dbo.Inventories WHERE ProductId IN ({ids}) GROUP BY ProductId) s
                  ON s.ProductId = p.Id;
                UPDATE v SET StockQuantity = i.CurrentStock
                FROM dbo.ProductVariants v
                JOIN dbo.Inventories i ON i.VariantId = v.Id
                WHERE v.ProductId IN ({ids});
                """, ct);
#pragma warning restore EF1002
        }

        private async Task NotifyAsync(IEnumerable<int> productIds, CancellationToken ct)
        {
            if (!_notifiers.Any()) return;
            foreach (var pid in productIds)
            {
                try
                {
                    var total = await _db.Products.AsNoTracking().Where(p => p.Id == pid).Select(p => p.InStock ?? 0).FirstOrDefaultAsync(ct);
                    foreach (var n in _notifiers) await n.InventoryUpdatedAsync(pid, total, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[SignalR] Failed to push inventory update for product {ProductId}", pid);
                }
            }
        }

        private async Task<int?> FindByKeyAsync(int? userId, string key, CancellationToken ct) =>
            await _db.Orders.AsNoTracking()
                .Where(o => o.IdempotencyKey == key && o.UserId == userId)
                .Select(o => (int?)o.Id).FirstOrDefaultAsync(ct);

        private static string? NormalizeKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            key = key.Trim();
            if (key.Length is < 8 or > 64 || !key.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or ':' or '.'))
                throw new ValidationException("Idempotency-Key phải dài 8–64 ký tự, chỉ gồm chữ, số và - _ : .");
            return key;
        }

        private static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains("UX_Orders_User_IdempotencyKey", StringComparison.OrdinalIgnoreCase);

        private static decimal ResolveShippingFee(string? method, decimal subTotal) =>
            method?.ToLowerInvariant() switch
            {
                "express" => 50_000m,
                "free" => 0m,
                _ => subTotal >= 10_000_000m ? 0m : 30_000m,
            };

        private static string Label(SellableUnit u) => u.VariantName == null ? u.ProductName : $"{u.ProductName} ({u.VariantName})";

        private static string? Truncate(string? s, int max) => s is { Length: > 0 } && s.Length > max ? s[..max] : s;
    }
}
