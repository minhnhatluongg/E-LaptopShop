using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Services
{
    /// <summary>
    /// Ghi một biến động tồn kho: cập nhật Inventories (số tồn, giá vốn bình quân, trạng thái), đồng bộ Products.InStock
    /// và thêm một dòng InventoryHistories. Quy ước dấu: nhập (+), xuất (−) — giống InventoryService.
    /// Không gọi SaveChanges; người gọi lưu trong cùng transaction.
    /// </summary>
    internal static class StockLedger
    {
        public const string RefOrder = "Order";
        public const string RefSupplierOrder = "SupplierOrder";
        public const string RefStocktake = "Stocktake";
        public const string RefManual = "Manual";

        public static InventoryStatus ComputeStatus(Inventory inv) =>
            inv.Status == InventoryStatus.Discontinued ? InventoryStatus.Discontinued
            : inv.CurrentStock <= 0 ? InventoryStatus.OutOfStock
            : inv.CurrentStock <= inv.MinimumStock ? InventoryStatus.LowStock
            : InventoryStatus.InStock;

        public static string StatusName(int currentStock, int minimumStock, InventoryStatus stored) =>
            stored == InventoryStatus.Discontinued ? "Discontinued"
            : currentStock <= 0 ? "OutOfStock"
            : currentStock <= minimumStock ? "LowStock"
            : "InStock";

        public static InventoryHistory Apply(
            ApplicationDbContext db, Inventory inv, int delta, InventoryTransactionType type, decimal unitCost,
            string? referenceType, int? referenceId, string? note, string? createdBy, DateTime at,
            bool updateAverageCost = false)
        {
            if (updateAverageCost && delta > 0)
            {
                var onHand = Math.Max(inv.CurrentStock, 0);
                inv.AverageCost = onHand == 0
                    ? unitCost
                    : Math.Round((onHand * inv.AverageCost + delta * unitCost) / (onHand + delta), 2);
                inv.LastPurchasePrice = unitCost;
            }

            inv.CurrentStock += delta;
            inv.Status = ComputeStatus(inv);
            inv.LastUpdated = at;
            // Bản sao: dòng cấp sản phẩm → Products.InStock = tồn; dòng biến thể → StockQuantity của biến thể,
            // Products.InStock (tổng các biến thể) cộng theo chênh lệch.
            if (inv.VariantId == null)
            {
                if (inv.Product != null)
                    inv.Product.InStock = inv.CurrentStock;
            }
            else
            {
                if (inv.Variant != null)
                    inv.Variant.StockQuantity = inv.CurrentStock;
                if (inv.Product != null)
                    inv.Product.InStock = Math.Max((inv.Product.InStock ?? 0) + delta, 0);
            }

            var history = new InventoryHistory
            {
                InventoryId = inv.Id,
                Inventory = inv,
                TransactionType = type.ToString(),
                Quantity = delta,
                UnitCost = unitCost,
                TransactionDate = at,
                ReferenceType = referenceType,
                ReferenceId = referenceId,
                Notes = note is { Length: > 500 } ? note[..500] : note,
                CreatedBy = createdBy is { Length: > 100 } ? createdBy[..100] : createdBy
            };
            db.InventoryHistories.Add(history);
            return history;
        }

        /// <summary>
        /// Lấy (có tracking, kèm Product/Variant) hoặc tạo dòng tồn kho của một đơn vị bán.
        /// Không truyền variantId: sản phẩm không có biến thể đang bán → dòng cấp sản phẩm (VariantId NULL) như trước;
        /// có đúng một biến thể đang bán hoặc một biến thể mặc định → dòng của biến thể đó; nhiều biến thể → 422 yêu cầu chọn phiên bản.
        /// </summary>
        public static async Task<Inventory> GetOrCreateAsync(ApplicationDbContext db, int productId, CancellationToken ct, int? variantId = null)
        {
            if (variantId == null)
            {
                var active = await db.ProductVariants.AsNoTracking()
                    .Where(v => v.ProductId == productId && v.IsActive)
                    .Select(v => new { v.Id, v.IsDefault })
                    .ToListAsync(ct);
                if (active.Count == 1) variantId = active[0].Id;
                else if (active.Count > 1)
                {
                    var defaults = active.Where(v => v.IsDefault).ToList();
                    if (defaults.Count != 1)
                        throw new E_LaptopShop.Application.Common.Exceptions.BusinessRuleException("VariantRequired",
                            $"Sản phẩm #{productId} có nhiều phiên bản — vui lòng chọn phiên bản cần cập nhật tồn kho.",
                            new { productId, variantIds = active.Select(v => v.Id) }, "VARIANT_REQUIRED");
                    variantId = defaults[0].Id;
                }
            }

            var inv = variantId is int vid
                ? await db.Inventories.Include(i => i.Product).Include(i => i.Variant)
                    .FirstOrDefaultAsync(i => i.VariantId == vid, ct)
                : await db.Inventories.Include(i => i.Product)
                    .Where(i => i.ProductId == productId && i.VariantId == null)
                    .OrderBy(i => i.Id)
                    .FirstOrDefaultAsync(ct);
            if (inv != null)
            {
                if (inv.ProductId != productId)
                    throw new E_LaptopShop.Application.Common.Exceptions.ValidationException(
                        $"Phiên bản #{variantId} không thuộc sản phẩm #{productId}.");
                return inv;
            }

            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
                          ?? throw new E_LaptopShop.Application.Common.Exceptions.NotFoundException($"Không tìm thấy sản phẩm #{productId}.");
            ProductVariant? variant = null;
            if (variantId is int v2)
            {
                variant = await db.ProductVariants.FirstOrDefaultAsync(v => v.Id == v2, ct)
                          ?? throw new E_LaptopShop.Application.Common.Exceptions.NotFoundException($"Không tìm thấy phiên bản #{v2}.");
                if (variant.ProductId != productId)
                    throw new E_LaptopShop.Application.Common.Exceptions.ValidationException(
                        $"Phiên bản #{v2} không thuộc sản phẩm #{productId}.");
            }
            inv = new Inventory
            {
                ProductId = productId,
                Product = product,
                VariantId = variant?.Id,
                Variant = variant,
                CurrentStock = Math.Max(variant != null ? variant.StockQuantity : product.InStock ?? 0, 0),
                MinimumStock = 5,
                ReorderPoint = 10,
                LastUpdated = DateTime.UtcNow,
            };
            inv.Status = ComputeStatus(inv);
            db.Inventories.Add(inv);
            await db.SaveChangesAsync(ct);
            return inv;
        }

        public static async Task<string> ActorNameAsync(ApplicationDbContext db, int userId, CancellationToken ct)
        {
            var name = await db.Users.AsNoTracking().Where(u => u.Id == userId)
                .Select(u => (u.FirstName + " " + u.LastName).Trim())
                .FirstOrDefaultAsync(ct);
            return string.IsNullOrWhiteSpace(name) ? $"User #{userId}" : name;
        }

        /// <summary>Chạy lại thao tác khi đụng optimistic lock (RowVersion) của Inventories, ví dụ có đơn hàng trừ kho cùng lúc.</summary>
        public static async Task<T> WithConcurrencyRetryAsync<T>(ApplicationDbContext db, Func<Task<T>> action, int attempts = 3)
        {
            for (var i = 1; ; i++)
            {
                try
                {
                    return await action();
                }
                catch (DbUpdateConcurrencyException) when (i < attempts)
                {
                    db.ChangeTracker.Clear();
                    await Task.Delay(50 * i);
                }
            }
        }
    }
}
