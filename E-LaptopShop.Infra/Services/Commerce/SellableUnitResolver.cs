using E_LaptopShop.Application.Common.Catalog;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Services.Commerce
{
    /// <summary>
    /// Xác định đơn vị bán theo quy tắc ở docs/09 mục 1. Một truy vấn cho cả danh sách (không N+1).
    /// </summary>
    public sealed class SellableUnitResolver : ISellableUnitResolver
    {
        private readonly ApplicationDbContext _db;

        public SellableUnitResolver(ApplicationDbContext db) => _db = db;

        public async Task<SellableUnit> ResolveAsync(int productId, int? variantId, CancellationToken ct = default)
        {
            var map = await TryResolveManyAsync(new[] { (productId, variantId) }, ct);
            var r = map[(productId, variantId)];
            if (r.Unit != null) return r.Unit;
            if (r.NotFound) throw new NotFoundException(r.Error ?? $"Không tìm thấy sản phẩm #{productId}.");
            throw new BusinessRuleException("NotPurchasable", r.Error ?? "Sản phẩm không bán được.",
                new { productId, variantId });
        }

        public async Task<IReadOnlyDictionary<(int ProductId, int? VariantId), SellableResolution>> TryResolveManyAsync(
            IEnumerable<(int ProductId, int? VariantId)> keys, CancellationToken ct = default)
        {
            var list = keys.Distinct().ToList();
            var result = new Dictionary<(int, int?), SellableResolution>();
            if (list.Count == 0) return result;

            var productIds = list.Select(k => k.ProductId).Distinct().ToList();
            var products = await _db.Products.AsNoTracking()
                .Where(p => productIds.Contains(p.Id))
                .Select(p => new
                {
                    p.Id, p.Name, p.Price, p.Discount, p.IsActive, p.CategoryId, p.InStock,
                    MainImage = p.ProductImages
                        .Where(i => i.IsActive && i.IsMain)
                        .OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                        .Select(i => i.ImageUrl ?? (i.SysFile != null ? i.SysFile.FileUrl : null))
                        .FirstOrDefault(),
                    Variants = p.ProductVariants.Select(v => new
                    {
                        v.Id, v.SKU, v.Name, v.Price, v.CompareAtPrice, v.IsActive, v.IsDefault, v.DisplayOrder, v.StockQuantity,
                        Image = v.Image != null ? v.Image.ImageUrl : null,
                        Options = v.AttributeValue
                            .OrderBy(a => a.Attribute.Id)
                            .Select(a => a.Attribute.Name + ": " + a.Value)
                            .ToList(),
                    }).ToList(),
                })
                .ToListAsync(ct);

            // Danh mục: bỏ qua query filter để nhận biết danh mục đã xóa mềm
            var categoryIds = products.Where(p => p.CategoryId.HasValue).Select(p => p.CategoryId!.Value).Distinct().ToList();
            var categories = await _db.Categories.IgnoreQueryFilters().AsNoTracking()
                .Where(c => categoryIds.Contains(c.Id))
                .Select(c => new { c.Id, Active = c.IsActive && !c.IsDeleted, c.GroupId })
                .ToDictionaryAsync(c => c.Id, ct);
            var groups = await _db.ProductGroups.AsNoTracking()
                .Select(g => new { g.Id, g.Code, g.IsActive })
                .ToDictionaryAsync(g => g.Id, ct);
            var defaultGroup = groups.Values.FirstOrDefault(g => g.Code == ProductGroupCodes.Default);

            var stock = await _db.Inventories.AsNoTracking()
                .Where(i => productIds.Contains(i.ProductId))
                .Select(i => new { i.ProductId, i.VariantId, i.CurrentStock, i.Status })
                .ToListAsync(ct);

            foreach (var key in list)
            {
                var p = products.FirstOrDefault(x => x.Id == key.ProductId);
                if (p == null)
                {
                    result[key] = new SellableResolution(null, $"Không tìm thấy sản phẩm #{key.ProductId}.", NotFound: true);
                    continue;
                }

                var cat = p.CategoryId.HasValue && categories.TryGetValue(p.CategoryId.Value, out var c) ? c : null;
                var group = cat?.GroupId is int gid && groups.TryGetValue(gid, out var g) ? g : defaultGroup;
                var categoryHidden = p.CategoryId.HasValue && (cat == null || !cat.Active);
                if (!p.IsActive || categoryHidden || group is { IsActive: false })
                {
                    result[key] = new SellableResolution(null, $"Sản phẩm \"{p.Name}\" đã ngừng bán.");
                    continue;
                }
                var groupCode = group?.Code ?? ProductGroupCodes.Default;

                // Chọn biến thể
                var active = p.Variants.Where(v => v.IsActive).OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id).ToList();
                var chosen = (int?)null;
                if (key.VariantId is int vid)
                {
                    var v = p.Variants.FirstOrDefault(x => x.Id == vid);
                    if (v == null)
                    {
                        result[key] = new SellableResolution(null, $"Phiên bản #{vid} không thuộc sản phẩm \"{p.Name}\".");
                        continue;
                    }
                    if (!v.IsActive)
                    {
                        result[key] = new SellableResolution(null, $"Phiên bản {v.SKU} của \"{p.Name}\" đã ngừng bán.");
                        continue;
                    }
                    chosen = vid;
                }
                else if (p.Variants.Count > 0)
                {
                    if (active.Count == 1) chosen = active[0].Id;
                    else if (active.FirstOrDefault(v => v.IsDefault) is { } d) chosen = d.Id;
                    else
                    {
                        result[key] = new SellableResolution(null, active.Count == 0
                            ? $"Sản phẩm \"{p.Name}\" tạm hết phiên bản đang bán."
                            : $"Vui lòng chọn phiên bản cho \"{p.Name}\".");
                        continue;
                    }
                }

                if (chosen is int variantId)
                {
                    var v = p.Variants.First(x => x.Id == variantId);
                    var inv = stock.FirstOrDefault(i => i.VariantId == variantId);
                    var available = inv == null ? Math.Max(v.StockQuantity, 0)
                        : inv.Status == InventoryStatus.Discontinued ? 0 : Math.Max(inv.CurrentStock, 0);
                    var variantName = !string.IsNullOrWhiteSpace(v.Name) ? v.Name
                        : v.Options.Count > 0 ? string.Join(" · ", v.Options) : null;
                    result[key] = new SellableResolution(new SellableUnit(
                        p.Id, variantId, p.Name, variantName, v.SKU,
                        CatalogPricing.VariantListPrice(v.Price, v.CompareAtPrice), v.Price,
                        available, v.Image ?? p.MainImage, groupCode), null);
                }
                else
                {
                    var inv = stock.FirstOrDefault(i => i.ProductId == p.Id && i.VariantId == null);
                    var available = inv == null ? Math.Max(p.InStock ?? 0, 0)
                        : inv.Status == InventoryStatus.Discontinued ? 0 : Math.Max(inv.CurrentStock, 0);
                    result[key] = new SellableResolution(new SellableUnit(
                        p.Id, null, p.Name, null, null,
                        p.Price, CatalogPricing.ProductFinalPrice(p.Price, p.Discount),
                        available, p.MainImage, groupCode), null);
                }
            }
            return result;
        }
    }
}
