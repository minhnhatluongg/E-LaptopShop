using AutoMapper.QueryableExtensions;
using E_LaptopShop.Application.Common.Catalog;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services.Commerce
{
    /// <summary>Phần 2: nhóm, cây danh mục, bộ lọc, tìm nhanh, gợi ý, so sánh, trang chủ. Chỉ dữ liệu công khai.</summary>
    public sealed partial class CatalogService
    {
        /// <summary>Trạng thái đơn được tính là đã bán (bỏ Pending/Cancelled/Returned/Refunded).</summary>
        private static readonly string[] SoldStatuses =
        {
            OrderStatus.Confirmed.ToString(), OrderStatus.Processing.ToString(), OrderStatus.Shipped.ToString(),
            OrderStatus.Delivered.ToString(), OrderStatus.Completed.ToString(),
        };

        private ProductGroupDto ToGroupDto(GroupInfo g, int count) => new()
        {
            Id = g.Id, Code = g.Code, Name = g.Name, Description = g.Description, Icon = g.Icon, DisplayOrder = g.DisplayOrder, ProductCount = count,
        };

        /// <summary>Số sản phẩm công khai theo danh mục (null = không danh mục).</summary>
        private async Task<Dictionary<int, int>> VisibleCountsByCategoryAsync(RefData r, CancellationToken ct)
        {
            var rows = await WherePubliclyVisible(_db.Products.AsNoTracking(), r)
                .GroupBy(p => p.CategoryId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync(ct);
            return rows.ToDictionary(x => x.Key ?? 0, x => x.Count);
        }

        public async Task<List<ProductGroupDto>> GetGroupsAsync(CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            var counts = await VisibleCountsByCategoryAsync(r, ct);
            var byGroup = counts.GroupBy(c => c.Key == 0 ? r.LaptopGroupId : r.GroupOf(c.Key)).ToDictionary(g => g.Key, g => g.Sum(x => x.Value));
            return r.Groups.Values.Where(g => g.IsActive).OrderBy(g => g.DisplayOrder).ThenBy(g => g.Id)
                .Select(g => ToGroupDto(g, byGroup.GetValueOrDefault(g.Id))).ToList();
        }

        public async Task<List<GroupCategoryTreeDto>> GetCategoryTreeAsync(string? group, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            GroupInfo? only = null;
            if (!string.IsNullOrWhiteSpace(group) && group.Trim() != ProductGroupCodes.All
                && (!r.GroupsByCode.TryGetValue(group.Trim(), out only) || !only.IsActive))
                throw new NotFoundException($"Không tìm thấy nhóm sản phẩm '{group}'.");

            var counts = await VisibleCountsByCategoryAsync(r, ct);
            var visible = r.Categories.Values.Where(c => r.VisibleCategoryIds.Contains(c.Id)).ToList();

            CategoryNodeDto Node(CategoryInfo c)
            {
                var children = visible.Where(x => x.ParentId == c.Id).OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name).Select(Node).ToList();
                return new CategoryNodeDto
                {
                    Id = c.Id, Name = c.Name, Slug = c.Slug, ParentId = c.ParentId, DisplayOrder = c.DisplayOrder,
                    GroupCode = r.Groups.GetValueOrDefault(r.GroupOf(c.Id))?.Code,
                    ProductCount = counts.GetValueOrDefault(c.Id) + children.Sum(x => x.ProductCount),
                    Children = children,
                };
            }

            var result = new List<GroupCategoryTreeDto>();
            foreach (var g in r.Groups.Values.Where(g => g.IsActive && (only == null || g.Id == only.Id)).OrderBy(g => g.DisplayOrder))
            {
                // Gốc của nhóm: danh mục thuộc nhóm mà cha không thuộc nhóm đó (hoặc không có cha)
                var roots = visible.Where(c => r.GroupOf(c.Id) == g.Id
                                               && (c.ParentId == null || !visible.Any(p => p.Id == c.ParentId) || r.GroupOf(c.ParentId) != g.Id))
                    .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).Select(Node).ToList();
                var uncategorized = g.Id == r.LaptopGroupId ? counts.GetValueOrDefault(0) : 0;
                result.Add(new GroupCategoryTreeDto
                {
                    Group = ToGroupDto(g, roots.Sum(x => x.ProductCount) + uncategorized),
                    Categories = roots,
                });
            }
            return result;
        }

        public async Task<CatalogFiltersDto> GetFiltersAsync(string group, int? categoryId, bool includeSubcategories, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            if (string.IsNullOrWhiteSpace(group) || !r.GroupsByCode.TryGetValue(group.Trim(), out var g) || !g.IsActive)
                throw new ValidationException("Cần tham số group hợp lệ (laptop, pc, ghe-gaming, chuot, ban-phim).");

            var baseQ = await BuildProductQueryAsync(new CatalogProductSearch
            {
                Group = g.Code, CategoryId = categoryId, IncludeSubcategories = includeSubcategories, CallerIsStaff = false,
            }, r, ct);

            var result = new CatalogFiltersDto { GroupCode = g.Code, CategoryId = categoryId };
            result.TotalProducts = await baseQ.CountAsync(ct);
            if (result.TotalProducts == 0) return result;

            // SQL Server không cho MIN/MAX trên biểu thức chứa subquery → lấy hai đầu bằng ORDER BY ... TOP 1
            var finalPrices = baseQ.Select(p => p.ProductVariants.Any(v => v.IsActive)
                ? p.ProductVariants.Where(v => v.IsActive).OrderByDescending(v => v.IsDefault).ThenBy(v => v.Price).Select(v => v.Price).FirstOrDefault()
                : Math.Round(p.Price * (1 - (p.Discount ?? 0) / 100m), 0));
            result.Price = new PriceRangeDto
            {
                Min = await finalPrices.OrderBy(x => x).Select(x => (decimal?)x).FirstOrDefaultAsync(ct),
                Max = await finalPrices.OrderByDescending(x => x).Select(x => (decimal?)x).FirstOrDefaultAsync(ct),
            };

            result.Brands = (await baseQ.Where(p => p.BrandId != null)
                    .GroupBy(p => new { p.BrandId, p.Brand!.Name, p.Brand.Slug })
                    .Select(x => new { x.Key.BrandId, x.Key.Name, x.Key.Slug, Count = x.Count() })
                    .ToListAsync(ct))
                .OrderByDescending(x => x.Count).ThenBy(x => x.Name)
                .Select(x => new FilterBrandDto { Id = x.BrandId!.Value, Name = x.Name, Slug = x.Slug, Count = x.Count }).ToList();

            var bindings = r.BindingsFor(g.Id, categoryId).Where(b => b.IsFilterable).ToList();
            if (bindings.Count == 0) return result;
            var attrIds = bindings.Select(b => b.Attr.Id).ToList();

            var specs = await baseQ.SelectMany(p => p.ProductSpecValues.Where(sv => attrIds.Contains(sv.AttributeId))
                    .Select(sv => new { ProductId = p.Id, sv.AttributeId, sv.AttributeValueId, sv.NumberValue, sv.BoolValue }))
                .ToListAsync(ct);
            var variantOpts = await baseQ.SelectMany(p => p.ProductVariants.Where(v => v.IsActive)
                    .SelectMany(v => v.AttributeValue.Where(av => attrIds.Contains(av.AttributeId))
                        .Select(av => new { ProductId = p.Id, av.AttributeId, ValueId = av.Id })))
                .ToListAsync(ct);
            var values = await _db.ProductAttributeValues.AsNoTracking().Where(v => attrIds.Contains(v.AttributeId))
                .Select(v => new { v.Id, v.AttributeId, v.Value, v.Slug, v.DisplayOrder }).ToListAsync(ct);

            foreach (var b in bindings)
            {
                var f = new FilterAttributeDto
                {
                    Code = b.Attr.Code, Name = b.Attr.Name, DataType = b.Attr.DataType, Unit = b.Attr.Unit, Section = b.Section,
                    DisplayOrder = b.DisplayOrder, IsVariantOption = b.IsVariantOption,
                };
                var aid = b.Attr.Id;
                switch (b.Attr.DataType)
                {
                    case AttributeDataTypes.Number:
                        var nums = specs.Where(s => s.AttributeId == aid && s.NumberValue != null).Select(s => s.NumberValue!.Value).ToList();
                        if (nums.Count == 0) continue;
                        f.Min = nums.Min(); f.Max = nums.Max();
                        break;
                    case AttributeDataTypes.Boolean:
                        foreach (var bv in new[] { true, false })
                        {
                            var c = specs.Where(s => s.AttributeId == aid && s.BoolValue == bv).Select(s => s.ProductId).Distinct().Count();
                            if (c > 0) f.Options.Add(new FilterOptionDto { Key = bv ? "true" : "false", Value = bv ? "Có" : "Không", Count = c });
                        }
                        break;
                    case AttributeDataTypes.Text:
                        continue; // văn bản tự do: không có danh sách lựa chọn
                    default:
                        var pairs = specs.Where(s => s.AttributeId == aid && s.AttributeValueId != null).Select(s => (s.ProductId, ValueId: s.AttributeValueId!.Value))
                            .Concat(variantOpts.Where(v => v.AttributeId == aid).Select(v => (v.ProductId, v.ValueId)))
                            .Distinct().ToList();
                        foreach (var v in values.Where(v => v.AttributeId == aid).OrderBy(v => v.DisplayOrder).ThenBy(v => v.Value))
                        {
                            var c = pairs.Count(p => p.ValueId == v.Id);
                            if (c > 0)
                                f.Options.Add(new FilterOptionDto { Key = v.Slug ?? v.Id.ToString(), ValueId = v.Id, Value = v.Value, Count = c });
                        }
                        break;
                }
                if (f.Options.Count > 0 || f.Min != null) result.Attributes.Add(f);
            }
            return result;
        }

        public async Task<QuickSearchResultDto> QuickSearchAsync(string query, string? group, int limit, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            var phrase = VietnameseText.Fold(query);
            var result = new QuickSearchResultDto { Query = (query ?? "").Trim() };
            if (phrase.Length == 0) return result;
            limit = Math.Clamp(limit, 1, 20);

            var q = await BuildProductQueryAsync(new CatalogProductSearch
            {
                Group = string.IsNullOrWhiteSpace(group) ? ProductGroupCodes.All : group, Search = query, CallerIsStaff = false,
            }, r, ct);

            var byCategory = await q.GroupBy(p => p.CategoryId).Select(x => new { x.Key, Count = x.Count() }).ToListAsync(ct);
            result.Groups = byCategory.GroupBy(x => x.Key == null ? r.LaptopGroupId : r.GroupOf(x.Key))
                .Where(x => r.Groups.ContainsKey(x.Key))
                .Select(x => new QuickSearchGroupDto { Code = r.Groups[x.Key].Code, Name = r.Groups[x.Key].Name, Count = x.Sum(y => y.Count) })
                .OrderBy(x => r.GroupsByCode[x.Code].DisplayOrder).ToList();

            // Tên khớp nguyên cụm lên trước, rồi hàng nổi bật, rồi mới nhất
            var items = await q
                .OrderByDescending(p => EF.Functions.Collate(p.Name, FoldCollation).Contains(phrase))
                .ThenByDescending(p => p.IsFeatured).ThenByDescending(p => p.Id)
                .Take(limit)
                .ProjectTo<ProductDto>(_mapper.ConfigurationProvider)
                .ToListAsync(ct);
            await EnrichAsync(items, false, ct);
            result.Items = items.Select(p => new QuickSearchItemDto
            {
                Id = p.Id, Name = p.Name, Slug = p.Slug, GroupCode = p.GroupCode, GroupName = p.GroupName, ImageUrl = p.MainImageUrl,
                ListPrice = p.ListPrice, FinalPrice = p.FinalPrice, DiscountPercent = p.DiscountPercent, IsAvailable = p.IsAvailable,
            }).ToList();
            return result;
        }

        public async Task<List<ProductDto>> GetRelatedAsync(int productId, int limit, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            var p0 = await _db.Products.AsNoTracking().Where(p => p.Id == productId)
                .Select(p => new { p.Id, p.IsActive, p.CategoryId, p.BrandId, p.Price }).FirstOrDefaultAsync(ct);
            if (p0 == null || !p0.IsActive || !r.CategoryVisible(p0.CategoryId))
                throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.");
            limit = Math.Clamp(limit, 1, 12);

            var groupCode = r.Groups[r.GroupOf(p0.CategoryId)].Code;
            var q = await BuildProductQueryAsync(new CatalogProductSearch { Group = groupCode, CallerIsStaff = false }, r, ct);
            var catId = p0.CategoryId;
            var brandId = p0.BrandId;
            var price = p0.Price;
            var items = await q.Where(p => p.Id != productId)
                .OrderByDescending(p => p.CategoryId == catId)
                .ThenByDescending(p => p.BrandId == brandId)
                .ThenBy(p => p.Price > price ? p.Price - price : price - p.Price)
                .ThenByDescending(p => p.Id)
                .Take(limit)
                .ProjectTo<ProductDto>(_mapper.ConfigurationProvider)
                .ToListAsync(ct);
            await EnrichAsync(items, false, ct);
            return items;
        }

        public async Task<CompareResultDto> CompareAsync(IReadOnlyList<int> productIds, CancellationToken ct = default)
        {
            var ids = (productIds ?? Array.Empty<int>()).Where(i => i > 0).Distinct().ToList();
            if (ids.Count == 0) throw new ValidationException("Cần ít nhất một sản phẩm để so sánh (ids=1,2,3).");
            if (ids.Count > 3) throw new ValidationException("Chỉ so sánh tối đa 3 sản phẩm.");

            var r = await RefAsync(ct);
            var visible = await FilterPubliclyVisibleAsync(ids, ct);
            var missing = ids.Where(i => !visible.Contains(i)).ToList();
            if (missing.Count > 0)
                throw new NotFoundException($"Không tìm thấy sản phẩm: {string.Join(", ", missing)}.");

            var priced = await LoadPricedAsync(ids, ct);
            var groups = priced.Values.Select(p => p.GroupId).Distinct().ToList();
            if (groups.Count > 1)
                throw new BusinessRuleException("CompareDifferentGroups", "Chỉ so sánh các sản phẩm cùng nhóm hàng.",
                    new { groups = groups.Select(x => r.Groups.GetValueOrDefault(x)?.Code) }, "COMPARE_DIFFERENT_GROUPS");

            var group = r.Groups[groups[0]];
            var products = await _db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
                .ProjectTo<ProductDto>(_mapper.ConfigurationProvider).ToListAsync(ct);
            products = ids.Select(i => products.First(p => p.Id == i)).ToList(); // giữ thứ tự người dùng chọn
            await EnrichAsync(products, false, ct);

            var specsByProduct = ids.ToDictionary(i => i, i => BuildSpecs(priced[i], r));
            // Hàng so sánh: thuộc tính IsComparable của nhóm theo thứ tự; dùng chung danh mục đầu tiên để lấy bộ hiệu lực
            var bindings = r.BindingsFor(group.Id, priced[ids[0]].Row.CategoryId).Where(b => b.IsComparable).ToList();
            var result = new CompareResultDto { GroupCode = group.Code, GroupName = group.Name, Products = products };
            foreach (var b in bindings)
            {
                var row = new CompareRowDto { Code = b.Attr.Code, Name = b.Attr.Name, Section = b.Section, Unit = b.Attr.Unit };
                foreach (var id in ids)
                {
                    var s = specsByProduct[id].FirstOrDefault(x => x.Code == b.Attr.Code);
                    row.Values.Add(new CompareCellDto { ProductId = id, Display = s?.Display, IsMissing = s == null });
                }
                if (row.Values.All(v => v.IsMissing)) continue; // không ai có dữ liệu → bỏ hàng
                row.IsDifferent = row.Values.Where(v => !v.IsMissing).Select(v => v.Display).Distinct().Count() > 1;
                result.Rows.Add(row);
            }
            return result;
        }

        public async Task<CatalogHomeDto> GetHomeAsync(int days, int limit, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            days = Math.Clamp(days, 1, 365);
            limit = Math.Clamp(limit, 1, 20);
            var home = new CatalogHomeDto { GeneratedAt = DateTime.UtcNow, Days = days };

            try
            {
                home.Banners = (await _banners.GetActiveByPositionAsync("HOMEPAGE_TOP", ct)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Catalog] Không lấy được banner trang chủ");
            }

            // Ứng viên công khai (chỉ Id/danh mục/cờ): một truy vấn, chia theo nhóm trong bộ nhớ
            var candidates = await WherePubliclyVisible(_db.Products.AsNoTracking(), r)
                .Select(p => new { p.Id, p.CategoryId, p.IsFeatured })
                .OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.Id)
                .ToListAsync(ct);
            var newest = candidates.OrderByDescending(c => c.Id).Select(c => c.Id).ToList();
            var featured = candidates.Where(c => c.IsFeatured).OrderByDescending(c => c.Id).Select(c => c.Id).ToList();

            var groupSections = r.Groups.Values.Where(g => g.IsActive).OrderBy(g => g.DisplayOrder)
                .Select(g => new
                {
                    Group = g,
                    Ids = candidates.Where(c => (c.CategoryId == null ? r.LaptopGroupId : r.GroupOf(c.CategoryId)) == g.Id).ToList(),
                }).ToList();

            // Đang giảm giá: theo tỷ lệ giảm thật (biến thể: CompareAt − Price; không biến thể: Discount)
            var onSale = await WherePubliclyVisible(_db.Products.AsNoTracking(), r)
                .Select(p => new
                {
                    p.Id,
                    Ratio = p.ProductVariants.Any(v => v.IsActive)
                        ? (p.ProductVariants.Where(v => v.IsActive && v.CompareAtPrice != null && v.CompareAtPrice > v.Price)
                            .Max(v => (decimal?)((v.CompareAtPrice!.Value - v.Price) / v.CompareAtPrice!.Value)) ?? 0m)
                        : (p.Discount ?? 0m) / 100m,
                })
                .Where(x => x.Ratio > 0)
                .OrderByDescending(x => x.Ratio).ThenByDescending(x => x.Id)
                .Take(limit)
                .Select(x => x.Id)
                .ToListAsync(ct);

            // Bán chạy: đơn hợp lệ trong N ngày, bỏ dòng quà 0đ
            var since = DateTime.UtcNow.AddDays(-days);
            var visibleSet = candidates.Select(c => c.Id).ToHashSet();
            var sold = (await _db.OrderItems.AsNoTracking()
                    .Where(oi => oi.Order.OrderDate >= since && SoldStatuses.Contains(oi.Order.Status) && oi.UnitPrice > 0)
                    .GroupBy(oi => oi.ProductId)
                    .Select(x => new { ProductId = x.Key, Qty = x.Sum(y => y.Quantity) })
                    .OrderByDescending(x => x.Qty).ThenBy(x => x.ProductId)
                    .Take(limit * 3)
                    .ToListAsync(ct))
                .Where(x => visibleSet.Contains(x.ProductId)).Take(limit).ToList();

            // Một lần chiếu + gắn giá cho toàn bộ Id cần dùng
            var need = groupSections.SelectMany(s => s.Ids.Take(limit).Select(c => c.Id))
                .Concat(featured.Take(limit)).Concat(newest.Take(limit * 2)).Concat(onSale).Concat(sold.Select(s => s.ProductId))
                .Distinct().ToList();
            var dtos = need.Count == 0 ? new List<ProductDto>()
                : await _db.Products.AsNoTracking().Where(p => need.Contains(p.Id)).ProjectTo<ProductDto>(_mapper.ConfigurationProvider).ToListAsync(ct);
            await EnrichAsync(dtos, false, ct);
            var byId = dtos.ToDictionary(d => d.Id);

            home.Groups = groupSections.Select(s => new HomeGroupSectionDto
            {
                Group = ToGroupDto(s.Group, s.Ids.Count),
                Products = s.Ids.Take(limit).Where(c => byId.ContainsKey(c.Id)).Select(c => byId[c.Id]).ToList(),
            }).ToList();

            HomeItemDto Item(int id, string source, int? qty = null) => new() { Product = byId[id], Source = source, SoldQuantity = qty };

            // Nổi bật: thiếu thì bù hàng mới, ghi đúng nguồn
            var featuredItems = featured.Take(limit).Where(byId.ContainsKey).Select(id => Item(id, "featured")).ToList();
            featuredItems.AddRange(newest.Where(id => byId.ContainsKey(id) && featuredItems.All(f => f.Product.Id != id))
                .Take(limit - featuredItems.Count).Select(id => Item(id, "newest")));
            home.Featured = new HomeSectionDto
            {
                Key = "featured",
                Source = featured.Count > 0 ? "featured" : "newest",
                Title = featured.Count > 0 ? "Sản phẩm nổi bật" : "Sản phẩm mới",
                Items = featuredItems,
            };

            home.OnSale = new HomeSectionDto
            {
                Key = "onSale", Source = "onsale", Title = "Đang giảm giá",
                Items = onSale.Where(byId.ContainsKey).Select(id => Item(id, "onsale")).ToList(),
            };

            var bestItems = sold.Where(s => byId.ContainsKey(s.ProductId)).Select(s => Item(s.ProductId, "bestseller", s.Qty)).ToList();
            var fillSource = featured.Count > 0 ? "featured" : "newest";
            var fill = (featured.Count > 0 ? featured.Concat(newest) : newest)
                .Where(id => byId.ContainsKey(id) && bestItems.All(b => b.Product.Id != id)).Distinct()
                .Take(limit - bestItems.Count)
                .Select(id => Item(id, featured.Contains(id) ? "featured" : "newest"));
            bestItems.AddRange(fill);
            home.BestSellers = new HomeSectionDto
            {
                Key = "bestSellers",
                Source = sold.Count > 0 ? "bestseller" : fillSource,
                Title = sold.Count > 0 ? $"Bán chạy {days} ngày qua" : (featured.Count > 0 ? "Sản phẩm nổi bật" : "Sản phẩm mới"),
                Items = bestItems,
            };
            return home;
        }
    }
}
