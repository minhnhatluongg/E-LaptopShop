using System.Globalization;
using System.Linq.Expressions;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using E_LaptopShop.Application.Common.Catalog;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services.Commerce
{
    /// <summary>
    /// Đọc catalog đa nhóm. Phần 1: dữ liệu tham chiếu (nhóm, danh mục, bộ thuộc tính), quyền hiển thị,
    /// tìm/lọc sản phẩm và gắn giá bán cuối / biến thể / thông số. Phần 2 (CatalogService.Browse.cs): các API duyệt.
    /// </summary>
    public sealed partial class CatalogService : ICatalogService
    {
        /// <summary>Collation gập dấu tiếng Việt (đã thử: đ→d, ư/ơ→u/o; Vietnamese_100_CI_AI thì không).</summary>
        private const string FoldCollation = "Latin1_General_100_CI_AI";
        private const int MaxSearchTokens = 6;
        private const int MaxAttrFilters = 10;
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        private readonly ApplicationDbContext _db;
        private readonly IMapper _mapper;
        private readonly IBannerService _banners;
        private readonly ILogger<CatalogService> _logger;
        private RefData? _ref;

        public CatalogService(ApplicationDbContext db, IMapper mapper, IBannerService banners, ILogger<CatalogService> logger)
        {
            _db = db; _mapper = mapper; _banners = banners; _logger = logger;
        }

        // ═══════════════════════════════════════════════════════════════ Dữ liệu tham chiếu

        private sealed record GroupInfo(int Id, string Code, string Name, string? Description, string? Icon, int DisplayOrder, bool IsActive);
        private sealed record CategoryInfo(int Id, string Name, string Slug, int? ParentId, int? GroupId, bool IsActive, bool IsDeleted, int DisplayOrder);
        private sealed record AttributeInfo(int Id, string Code, string Name, string DataType, string? Unit);
        private sealed record BindingInfo(int GroupId, int? CategoryId, AttributeInfo Attr, string? Section, int DisplayOrder,
            bool IsRequired, bool IsFilterable, bool IsComparable, bool ShowOnCard, bool IsVariantOption, string? Template);

        private sealed class RefData
        {
            public Dictionary<int, GroupInfo> Groups = new();
            public Dictionary<string, GroupInfo> GroupsByCode = new(StringComparer.OrdinalIgnoreCase);
            public Dictionary<int, CategoryInfo> Categories = new();
            public Dictionary<int, AttributeInfo> Attributes = new();
            public List<BindingInfo> Bindings = new();
            public int LaptopGroupId;
            public HashSet<int> VisibleCategoryIds = new();

            /// <summary>Nhóm của danh mục: GroupId của nó hoặc của tổ tiên gần nhất; không có → laptop.</summary>
            public int GroupOf(int? categoryId)
            {
                var guard = 0;
                while (categoryId is int id && Categories.TryGetValue(id, out var c) && guard++ < 20)
                {
                    if (c.GroupId is int g) return g;
                    categoryId = c.ParentId;
                }
                return LaptopGroupId;
            }

            public bool GroupVisible(int groupId) => Groups.TryGetValue(groupId, out var g) && g.IsActive;

            /// <summary>Sản phẩm không danh mục được tính vào laptop (mặc định cũ).</summary>
            public bool CategoryVisible(int? categoryId) =>
                categoryId is int id ? VisibleCategoryIds.Contains(id) : GroupVisible(LaptopGroupId);

            public List<int> SelfAndDescendants(int categoryId)
            {
                var result = new List<int> { categoryId };
                for (var i = 0; i < result.Count && i < 1000; i++)
                    result.AddRange(Categories.Values.Where(c => c.ParentId == result[i] && !result.Contains(c.Id)).Select(c => c.Id));
                return result;
            }

            public List<int> CategoryIdsOfGroup(int groupId) =>
                Categories.Values.Where(c => GroupOf(c.Id) == groupId).Select(c => c.Id).ToList();

            public List<CategoryInfo> Ancestry(int? categoryId)
            {
                var chain = new List<CategoryInfo>();
                var guard = 0;
                while (categoryId is int id && Categories.TryGetValue(id, out var c) && guard++ < 20)
                {
                    chain.Insert(0, c);
                    categoryId = c.ParentId;
                }
                return chain;
            }

            /// <summary>Bộ thuộc tính hiệu lực cho (nhóm, danh mục): dòng riêng của danh mục (hoặc tổ tiên) đè dòng chung của nhóm.</summary>
            public List<BindingInfo> BindingsFor(int groupId, int? categoryId)
            {
                var ancestry = Ancestry(categoryId).Select(c => c.Id).ToList();
                return Bindings
                    .Where(b => b.GroupId == groupId && (b.CategoryId == null || ancestry.Contains(b.CategoryId.Value)))
                    .GroupBy(b => b.Attr.Id)
                    .Select(g => g.OrderByDescending(b => b.CategoryId == null ? -1 : ancestry.IndexOf(b.CategoryId.Value)).First())
                    .OrderBy(b => b.DisplayOrder).ThenBy(b => b.Attr.Id)
                    .ToList();
            }
        }

        private async Task<RefData> RefAsync(CancellationToken ct)
        {
            if (_ref != null) return _ref;
            var r = new RefData();
            foreach (var g in await _db.ProductGroups.AsNoTracking()
                         .Select(g => new GroupInfo(g.Id, g.Code, g.Name, g.Description, g.Icon, g.DisplayOrder, g.IsActive))
                         .ToListAsync(ct))
            {
                r.Groups[g.Id] = g;
                r.GroupsByCode[g.Code] = g;
            }
            r.LaptopGroupId = r.GroupsByCode.TryGetValue(ProductGroupCodes.Laptop, out var lap) ? lap.Id : 0;

            foreach (var c in await _db.Categories.IgnoreQueryFilters().AsNoTracking()
                         .Select(c => new CategoryInfo(c.Id, c.Name, c.Slug, c.ParentId, c.GroupId, c.IsActive, c.IsDeleted, c.DisplayOrder))
                         .ToListAsync(ct))
                r.Categories[c.Id] = c;

            foreach (var a in await _db.ProductAttributes.AsNoTracking()
                         .Select(a => new AttributeInfo(a.Id, a.Slug, a.Name, a.DataType, a.Unit))
                         .ToListAsync(ct))
                r.Attributes[a.Id] = a;

            r.Bindings = (await _db.CategoryAttributes.AsNoTracking()
                    .Select(b => new { b.GroupId, b.CategoryId, b.AttributeId, b.Section, b.DisplayOrder, b.IsRequired, b.IsFilterable,
                                       b.IsComparable, b.ShowOnCard, b.IsVariantOption, b.DisplayTemplate })
                    .ToListAsync(ct))
                .Where(b => r.Attributes.ContainsKey(b.AttributeId))
                .Select(b => new BindingInfo(b.GroupId, b.CategoryId, r.Attributes[b.AttributeId], b.Section, b.DisplayOrder, b.IsRequired,
                    b.IsFilterable, b.IsComparable, b.ShowOnCard, b.IsVariantOption, b.DisplayTemplate))
                .ToList();

            // Danh mục hiển thị: chính nó + mọi tổ tiên đang hoạt động, chưa xóa, và nhóm đang hoạt động
            foreach (var c in r.Categories.Values)
            {
                var chain = r.Ancestry(c.Id);
                if (chain.All(x => x.IsActive && !x.IsDeleted) && r.GroupVisible(r.GroupOf(c.Id)))
                    r.VisibleCategoryIds.Add(c.Id);
            }
            return _ref = r;
        }

        // ═══════════════════════════════════════════════════════════════ Quyền hiển thị

        /// <summary>Điều kiện SQL "khách được thấy": sản phẩm đang bán, danh mục (và tổ tiên) + nhóm đang hoạt động.</summary>
        private static IQueryable<Product> WherePubliclyVisible(IQueryable<Product> q, RefData r)
        {
            var visibleCats = r.VisibleCategoryIds.ToList();
            var noCategoryOk = r.GroupVisible(r.LaptopGroupId);
            return q.Where(p => p.IsActive
                && ((p.CategoryId == null && noCategoryOk) || (p.CategoryId != null && visibleCats.Contains(p.CategoryId.Value))));
        }

        public async Task<bool> IsPubliclyVisibleAsync(int productId, CancellationToken ct = default) =>
            (await FilterPubliclyVisibleAsync(new[] { productId }, ct)).Contains(productId);

        public async Task<IReadOnlySet<int>> FilterPubliclyVisibleAsync(IEnumerable<int> productIds, CancellationToken ct = default)
        {
            var ids = productIds.Distinct().Take(500).ToList();
            if (ids.Count == 0) return new HashSet<int>();
            var r = await RefAsync(ct);
            var rows = await _db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.IsActive, p.CategoryId }).ToListAsync(ct);
            return rows.Where(p => p.IsActive && r.CategoryVisible(p.CategoryId)).Select(p => p.Id).ToHashSet();
        }

        // ═══════════════════════════════════════════════════════════════ Tìm / lọc

        public async Task<PagedResult<ProductDto>> SearchProductsAsync(CatalogProductSearch s, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            var pageNumber = s.PageNumber < 1 ? 1 : s.PageNumber;
            var pageSize = s.PageSize < 1 ? 10 : Math.Min(s.PageSize, 50);

            var q = await BuildProductQueryAsync(s, r, ct);
            var total = await q.CountAsync(ct);
            var ordered = ApplySort(q, s.SortBy, s.IsAscending);
            var items = await ordered.Skip((pageNumber - 1) * pageSize).Take(pageSize)
                .ProjectTo<ProductDto>(_mapper.ConfigurationProvider)
                .ToListAsync(ct);
            await EnrichAsync(items, withVariants: false, ct);
            return new PagedResult<ProductDto>(items, pageNumber, pageSize, total);
        }

        private async Task<IQueryable<Product>> BuildProductQueryAsync(CatalogProductSearch s, RefData r, CancellationToken ct)
        {
            // Giữ nghĩa và mã lỗi cũ cho tham số cũ (ArgumentException → 400 INVALID_ARGUMENT)
            if (s.MinPrice < 0) throw new ArgumentException("Minimum price cannot be negative");
            if (s.MaxPrice < 0) throw new ArgumentException("Maximum price cannot be negative");
            if (s.MinDiscount < 0) throw new ArgumentException("Minimum discount cannot be negative");
            if (s.MaxDiscount > 100) throw new ArgumentException("Maximum discount cannot exceed 100%");
            if (s.FinalPriceMin < 0 || s.FinalPriceMax < 0) throw new ValidationException("Giá bán không được âm.");

            IQueryable<Product> q = _db.Products.AsNoTracking();

            // Khách: chỉ sản phẩm đang bán trong danh mục/nhóm đang hoạt động (bỏ qua isActive=false)
            if (!s.CallerIsStaff) q = WherePubliclyVisible(q, r);
            else if (s.IsActive.HasValue) q = q.Where(p => p.IsActive == s.IsActive.Value);

            // Nhóm: mặc định laptop cho màn cửa hàng cũ (chưa hiểu nhóm khác); quản trị không truyền isActive → mọi nhóm
            var group = s.Group?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(group) && s.CategoryId == null && (!s.CallerIsStaff || s.IsActive == true))
                group = ProductGroupCodes.Default;
            if (!string.IsNullOrEmpty(group) && group != ProductGroupCodes.All)
            {
                if (!r.GroupsByCode.TryGetValue(group, out var g))
                    throw new ValidationException($"Nhóm sản phẩm '{s.Group}' không tồn tại.");
                var cats = r.CategoryIdsOfGroup(g.Id);
                var includeNoCategory = g.Id == r.LaptopGroupId;
                q = q.Where(p => (p.CategoryId == null && includeNoCategory) || (p.CategoryId != null && cats.Contains(p.CategoryId.Value)));
            }

            if (s.CategoryId is int cid)
            {
                var ids = s.IncludeSubcategories ? r.SelfAndDescendants(cid) : new List<int> { cid };
                q = q.Where(p => p.CategoryId != null && ids.Contains(p.CategoryId.Value));
            }
            if (s.BrandId is int bid) q = q.Where(p => p.BrandId == bid);

            // Giá niêm yết (nghĩa cũ), đảo nếu min > max như trước
            decimal? minP = s.MinPrice, maxP = s.MaxPrice;
            if (minP > maxP) (minP, maxP) = (maxP, minP);
            if (minP is decimal mn) q = q.Where(p => p.Price >= mn);
            if (maxP is decimal mx) q = q.Where(p => p.Price <= mx);

            decimal? minD = s.MinDiscount, maxD = s.MaxDiscount;
            if (minD > maxD) (minD, maxD) = (maxD, minD);
            if (minD is decimal dmn) q = q.Where(p => p.Discount >= dmn);
            if (maxD is decimal dmx) q = q.Where(p => p.Discount <= dmx);

            // Còn hàng theo đơn vị bán (cùng quy tắc với LoadPricedAsync), không dựa vào cột phản chiếu Products.InStock
            if (s.InStock is bool inStock)
                q = inStock ? q.Where(SellableInStock) : q.Where(Not(SellableInStock));

            // Giá bán cuối
            decimal? fMin = s.FinalPriceMin, fMax = s.FinalPriceMax;
            if (fMin > fMax) (fMin, fMax) = (fMax, fMin);
            if (fMin is decimal fmn)
                q = q.Where(p => (p.ProductVariants.Any(v => v.IsActive)
                    ? p.ProductVariants.Where(v => v.IsActive).OrderByDescending(v => v.IsDefault).ThenBy(v => v.Price).Select(v => v.Price).FirstOrDefault()
                    : Math.Round(p.Price * (1 - (p.Discount ?? 0) / 100m), 0)) >= fmn);
            if (fMax is decimal fmx)
                q = q.Where(p => (p.ProductVariants.Any(v => v.IsActive)
                    ? p.ProductVariants.Where(v => v.IsActive).OrderByDescending(v => v.IsDefault).ThenBy(v => v.Price).Select(v => v.Price).FirstOrDefault()
                    : Math.Round(p.Price * (1 - (p.Discount ?? 0) / 100m), 0)) <= fmx);

            if (s.OnSale is bool onSale)
            {
                q = onSale
                    ? q.Where(p => p.ProductVariants.Any(v => v.IsActive && v.CompareAtPrice != null && v.CompareAtPrice > v.Price)
                                   || (!p.ProductVariants.Any(v => v.IsActive) && p.Discount > 0))
                    : q.Where(p => !(p.ProductVariants.Any(v => v.IsActive && v.CompareAtPrice != null && v.CompareAtPrice > v.Price)
                                   || (!p.ProductVariants.Any(v => v.IsActive) && p.Discount > 0)));
            }

            q = await ApplyAttributeFiltersAsync(q, s.Attr, r, ct);
            q = ApplySearch(q, s.Search);
            return q;
        }

        /// <summary>attr=code:k1,k2 (Option/MultiOption: slug hoặc Id giá trị; khớp cả thông số lẫn biến thể) | code:min-max | code:true.</summary>
        private async Task<IQueryable<Product>> ApplyAttributeFiltersAsync(IQueryable<Product> q, IReadOnlyList<string> attrs, RefData r, CancellationToken ct)
        {
            var list = (attrs ?? Array.Empty<string>()).Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            if (list.Count == 0) return q;
            if (list.Count > MaxAttrFilters) throw new ValidationException($"Tối đa {MaxAttrFilters} bộ lọc thuộc tính.");

            foreach (var raw in list)
            {
                var sep = raw.IndexOf(':');
                if (sep <= 0 || sep == raw.Length - 1)
                    throw new ValidationException($"Bộ lọc thuộc tính '{raw}' không đúng dạng ma-thuoc-tinh:gia-tri.");
                var code = raw[..sep].Trim().ToLowerInvariant();
                var spec = raw[(sep + 1)..].Trim();
                var attr = r.Attributes.Values.FirstOrDefault(a => string.Equals(a.Code, code, StringComparison.OrdinalIgnoreCase))
                           ?? throw new ValidationException($"Thuộc tính lọc '{code}' không tồn tại.");
                var aid = attr.Id;

                switch (attr.DataType)
                {
                    case AttributeDataTypes.Number:
                    {
                        var (min, max) = ParseRange(spec, code);
                        q = q.Where(p => p.ProductSpecValues.Any(sv => sv.AttributeId == aid && sv.NumberValue != null
                            && (min == null || sv.NumberValue >= min) && (max == null || sv.NumberValue <= max)));
                        break;
                    }
                    case AttributeDataTypes.Boolean:
                    {
                        bool b = spec.ToLowerInvariant() switch
                        {
                            "true" or "1" or "co" or "yes" => true,
                            "false" or "0" or "khong" or "no" => false,
                            _ => throw new ValidationException($"Bộ lọc '{code}' chỉ nhận true/false."),
                        };
                        q = q.Where(p => p.ProductSpecValues.Any(sv => sv.AttributeId == aid && sv.BoolValue == b));
                        break;
                    }
                    case AttributeDataTypes.Text:
                    {
                        var t = VietnameseText.Fold(spec);
                        q = q.Where(p => p.ProductSpecValues.Any(sv => sv.AttributeId == aid && sv.TextValue != null
                            && EF.Functions.Collate(sv.TextValue, FoldCollation).Contains(t)));
                        break;
                    }
                    default: // Option, MultiOption
                    {
                        var keys = spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(k => k.ToLowerInvariant()).Distinct().Take(20).ToList();
                        var idKeys = keys.Select(k => int.TryParse(k, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0)
                            .Where(id => id > 0).ToList();
                        var valueIds = await _db.ProductAttributeValues.AsNoTracking()
                            .Where(v => v.AttributeId == aid && ((v.Slug != null && keys.Contains(v.Slug)) || idKeys.Contains(v.Id)))
                            .Select(v => v.Id).ToListAsync(ct);
                        if (valueIds.Count == 0) return q.Where(p => false); // không giá trị nào khớp → không kết quả
                        q = q.Where(p =>
                            p.ProductSpecValues.Any(sv => sv.AttributeId == aid && sv.AttributeValueId != null && valueIds.Contains(sv.AttributeValueId.Value))
                            || p.ProductVariants.Any(v => v.IsActive && v.AttributeValue.Any(av => valueIds.Contains(av.Id))));
                        break;
                    }
                }
            }
            return q;
        }

        private static (decimal? Min, decimal? Max) ParseRange(string spec, string code)
        {
            // "min-max", "min-", "-max" hoặc một số (= đúng giá trị); số không âm, dấu chấm thập phân
            decimal? Parse(string x) => string.IsNullOrWhiteSpace(x) ? null
                : decimal.TryParse(x.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) ? d
                : throw new ValidationException($"Bộ lọc '{code}' cần dạng min-max (số).");
            var dash = spec.IndexOf('-');
            if (dash < 0) { var v = Parse(spec); return (v, v); }
            var min = Parse(spec[..dash]);
            var max = Parse(spec[(dash + 1)..]);
            if (min == null && max == null) throw new ValidationException($"Bộ lọc '{code}' cần dạng min-max (số).");
            if (min > max) (min, max) = (max, min);
            return (min, max);
        }

        /// <summary>Mỗi từ phải khớp (tên, thương hiệu, danh mục, nhóm, SKU/tên biến thể, thông số); hoặc cả cụm khớp mô tả.</summary>
        private static IQueryable<Product> ApplySearch(IQueryable<Product> q, string? search)
        {
            var phrase = VietnameseText.Fold(search);
            if (phrase.Length == 0) return q;
            if (phrase.Length > 100) phrase = phrase[..100];
            var tokens = phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().Take(MaxSearchTokens).ToList();

            Expression<Func<Product, bool>>? all = null;
            foreach (var t in tokens)
            {
                var token = t;
                Expression<Func<Product, bool>> m = p =>
                    EF.Functions.Collate(p.Name, FoldCollation).Contains(token)
                    || (p.Brand != null && EF.Functions.Collate(p.Brand.Name, FoldCollation).Contains(token))
                    || (p.Category != null && (EF.Functions.Collate(p.Category.Name, FoldCollation).Contains(token)
                        || (p.Category.Group != null && EF.Functions.Collate(p.Category.Group.Name, FoldCollation).Contains(token))))
                    || p.ProductVariants.Any(v => v.IsActive && (EF.Functions.Collate(v.SKU, FoldCollation).Contains(token)
                        || (v.Name != null && EF.Functions.Collate(v.Name, FoldCollation).Contains(token))))
                    || p.ProductSpecifications.Any(sp =>
                        (sp.CPU != null && EF.Functions.Collate(sp.CPU, FoldCollation).Contains(token))
                        || (sp.GPU != null && EF.Functions.Collate(sp.GPU, FoldCollation).Contains(token))
                        || (sp.RAM != null && EF.Functions.Collate(sp.RAM, FoldCollation).Contains(token))
                        || (sp.Storage != null && EF.Functions.Collate(sp.Storage, FoldCollation).Contains(token)))
                    || p.ProductSpecValues.Any(sv =>
                        (sv.TextValue != null && EF.Functions.Collate(sv.TextValue, FoldCollation).Contains(token))
                        || (sv.AttributeValue != null && EF.Functions.Collate(sv.AttributeValue.Value, FoldCollation).Contains(token)));
                all = all == null ? m : AndAlso(all, m);
            }
            Expression<Func<Product, bool>> desc = p => p.Description != null && EF.Functions.Collate(p.Description, FoldCollation).Contains(phrase);
            return q.Where(OrElse(all!, desc));
        }

        // Đơn vị bán còn hàng: biến thể đang bán có dòng tồn > 0 (không có dòng thì dùng StockQuantity);
        // sản phẩm không biến thể: dòng cấp sản phẩm > 0 (không có dòng thì dùng InStock). Ngừng kinh doanh = hết.
        private static readonly Expression<Func<Product, bool>> SellableInStock = p => p.ProductVariants.Any(v => v.IsActive)
            ? p.ProductVariants.Any(v => v.IsActive && (v.Inventories.Any()
                ? v.Inventories.Any(i => i.CurrentStock > 0 && i.Status != InventoryStatus.Discontinued)
                : v.StockQuantity > 0))
            : (p.Inventories.Any(i => i.VariantId == null)
                ? p.Inventories.Any(i => i.VariantId == null && i.CurrentStock > 0 && i.Status != InventoryStatus.Discontinued)
                : p.InStock > 0);

        private static Expression<Func<T, bool>> Not<T>(Expression<Func<T, bool>> e) =>
            Expression.Lambda<Func<T, bool>>(Expression.Not(e.Body), e.Parameters);

        // Biến thể đại diện = mặc định, không có thì rẻ nhất (cùng quy tắc với LoadPricedAsync)
        private static readonly Expression<Func<Product, decimal>> FinalPriceSortKey = p => p.ProductVariants.Any(v => v.IsActive)
            ? p.ProductVariants.Where(v => v.IsActive).OrderByDescending(v => v.IsDefault).ThenBy(v => v.Price).Select(v => v.Price).FirstOrDefault()
            : Math.Round(p.Price * (1 - (p.Discount ?? 0) / 100m), 0);

        private static readonly Expression<Func<Product, decimal>> DiscountSortKey = p => p.ProductVariants.Any(v => v.IsActive)
            ? p.ProductVariants.Where(v => v.IsActive).OrderByDescending(v => v.IsDefault).ThenBy(v => v.Price)
                .Select(v => v.CompareAtPrice != null && v.CompareAtPrice > v.Price ? (v.CompareAtPrice.Value - v.Price) * 100m / v.CompareAtPrice.Value : 0m)
                .FirstOrDefault()
            : (p.Discount ?? 0m);

        private static IQueryable<Product> ApplySort(IQueryable<Product> q, string? sortBy, bool asc)
        {
            var key = sortBy?.Trim().ToLowerInvariant();
            IOrderedQueryable<Product> o = key switch
            {
                "name" => asc ? q.OrderBy(p => p.Name) : q.OrderByDescending(p => p.Name),
                "price" => asc ? q.OrderBy(p => p.Price) : q.OrderByDescending(p => p.Price),
                "finalprice" => asc ? q.OrderBy(FinalPriceSortKey) : q.OrderByDescending(FinalPriceSortKey),
                // % giảm thật: biến thể đại diện (CompareAt so với giá bán), không dùng cột Discount phản chiếu
                "discount" => asc ? q.OrderBy(DiscountSortKey) : q.OrderByDescending(DiscountSortKey),
                "createdat" or "newest" => asc ? q.OrderBy(p => p.CreatedAt) : q.OrderByDescending(p => p.CreatedAt),
                "stock" => asc ? q.OrderBy(p => p.InStock) : q.OrderByDescending(p => p.InStock),
                "categoryname" => asc ? q.OrderBy(p => p.Category!.Name) : q.OrderByDescending(p => p.Category!.Name),
                "brandname" => asc ? q.OrderBy(p => p.Brand!.Name) : q.OrderByDescending(p => p.Brand!.Name),
                "brandid" => asc ? q.OrderBy(p => p.BrandId) : q.OrderByDescending(p => p.BrandId),
                "featured" => asc ? q.OrderBy(p => p.IsFeatured) : q.OrderByDescending(p => p.IsFeatured),
                "id" => asc ? q.OrderBy(p => p.Id) : q.OrderByDescending(p => p.Id),
                _ => q.OrderByDescending(p => p.Id), // mặc định cũ: mới nhất trước
            };
            // Tie-break ổn định để phân trang không lặp/sót
            return key is null or "id" || !IsKnownSort(key) ? o : (asc ? o.ThenBy(p => p.Id) : o.ThenByDescending(p => p.Id));
        }

        private static bool IsKnownSort(string key) => key is "name" or "price" or "finalprice" or "discount" or "createdat" or "newest"
            or "stock" or "categoryname" or "brandname" or "brandid" or "featured" or "id";

        // ═══════════════════════════════════════════════════════════════ Gắn nhóm / giá / biến thể / thông số

        private sealed class ProductRow
        {
            public int Id { get; set; }
            public decimal Price { get; set; }
            public decimal? Discount { get; set; }
            public bool IsActive { get; set; }
            public bool IsFeatured { get; set; }
            public int? CategoryId { get; set; }
            public int? InStock { get; set; }
            public List<VariantRow> Variants { get; set; } = new();
            public List<SpecRow> Specs { get; set; } = new();
            public LegacySpecRow? Legacy { get; set; }
        }

        private sealed class VariantRow
        {
            public int Id { get; set; }
            public string Sku { get; set; } = "";
            public string? Name { get; set; }
            public decimal Price { get; set; }
            public decimal? CompareAtPrice { get; set; }
            public bool IsDefault { get; set; }
            public int StockQuantity { get; set; }
            public string? ImageUrl { get; set; }
            public List<OptionRow> Options { get; set; } = new();
        }

        private sealed class OptionRow
        {
            public int ValueId { get; set; }
            public string Value { get; set; } = "";
            public string? Slug { get; set; }
            public int AttributeId { get; set; }
            public string AttributeCode { get; set; } = "";
            public string AttributeName { get; set; } = "";
        }

        private sealed class SpecRow
        {
            public int AttributeId { get; set; }
            public int? AttributeValueId { get; set; }
            public string? Value { get; set; }
            public string? TextValue { get; set; }
            public decimal? NumberValue { get; set; }
            public bool? BoolValue { get; set; }
        }

        private sealed class LegacySpecRow
        {
            public string? CPU { get; set; }
            public string? GPU { get; set; }
            public string? RAM { get; set; }
            public string? Storage { get; set; }
            public string? Screen { get; set; }
            public string? Battery { get; set; }
            public string? Weight { get; set; }
            public string? OS { get; set; }
            public string? Ports { get; set; }
        }

        /// <summary>Giá/tồn/biến thể đã tính cho một sản phẩm.</summary>
        private sealed class Priced
        {
            public ProductRow Row = null!;
            public int GroupId;
            public bool Visible;
            public decimal ListPrice, FinalPrice;
            public VariantRow? Representative;
            public int? DefaultVariantId;
            public bool PriceFrom;
            public bool Available;
            public Dictionary<int, int> VariantAvailable = new();
        }

        private async Task<Dictionary<int, Priced>> LoadPricedAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            var r = await RefAsync(ct);
            if (ids.Count == 0) return new Dictionary<int, Priced>();
            var idList = ids.Distinct().ToList();

            var rows = await _db.Products.AsNoTracking().Where(p => idList.Contains(p.Id))
                .Select(p => new ProductRow
                {
                    Id = p.Id, Price = p.Price, Discount = p.Discount, IsActive = p.IsActive, IsFeatured = p.IsFeatured,
                    CategoryId = p.CategoryId, InStock = p.InStock,
                    Variants = p.ProductVariants.Where(v => v.IsActive)
                        .OrderByDescending(v => v.IsDefault).ThenBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                        .Select(v => new VariantRow
                        {
                            Id = v.Id, Sku = v.SKU, Name = v.Name, Price = v.Price, CompareAtPrice = v.CompareAtPrice,
                            IsDefault = v.IsDefault, StockQuantity = v.StockQuantity,
                            ImageUrl = v.Image != null ? (v.Image.ImageUrl ?? (v.Image.SysFile != null ? v.Image.SysFile.FileUrl : null)) : null,
                            Options = v.AttributeValue.OrderBy(av => av.AttributeId).ThenBy(av => av.DisplayOrder)
                                .Select(av => new OptionRow
                                {
                                    ValueId = av.Id, Value = av.Value, Slug = av.Slug, AttributeId = av.AttributeId,
                                    AttributeCode = av.Attribute.Slug, AttributeName = av.Attribute.Name,
                                }).ToList(),
                        }).ToList(),
                    Specs = p.ProductSpecValues.OrderBy(sv => sv.DisplayOrder).ThenBy(sv => sv.Id)
                        .Select(sv => new SpecRow
                        {
                            AttributeId = sv.AttributeId, AttributeValueId = sv.AttributeValueId,
                            Value = sv.AttributeValue != null ? sv.AttributeValue.Value : null,
                            TextValue = sv.TextValue, NumberValue = sv.NumberValue, BoolValue = sv.BoolValue,
                        }).ToList(),
                    Legacy = p.ProductSpecifications.OrderBy(sp => sp.Id)
                        .Select(sp => new LegacySpecRow
                        {
                            CPU = sp.CPU, GPU = sp.GPU, RAM = sp.RAM, Storage = sp.Storage, Screen = sp.Screen,
                            Battery = sp.Battery, Weight = sp.Weight, OS = sp.OS, Ports = sp.Ports,
                        }).FirstOrDefault(),
                })
                .AsSplitQuery()
                .ToListAsync(ct);

            var inventory = await _db.Inventories.AsNoTracking().Where(i => idList.Contains(i.ProductId))
                .Select(i => new { i.ProductId, i.VariantId, i.CurrentStock, i.Status })
                .ToListAsync(ct);
            int Stock(int productId, int? variantId, int fallback)
            {
                var row = inventory.FirstOrDefault(i => i.ProductId == productId && i.VariantId == variantId);
                if (row == null) return Math.Max(fallback, 0);
                return row.Status == InventoryStatus.Discontinued ? 0 : Math.Max(row.CurrentStock, 0);
            }

            var result = new Dictionary<int, Priced>();
            foreach (var row in rows)
            {
                var pr = new Priced
                {
                    Row = row,
                    GroupId = r.GroupOf(row.CategoryId),
                    Visible = row.IsActive && r.CategoryVisible(row.CategoryId),
                };
                if (row.Variants.Count == 0)
                {
                    pr.ListPrice = row.Price;
                    pr.FinalPrice = CatalogPricing.ProductFinalPrice(row.Price, row.Discount);
                    pr.Available = pr.Visible && Stock(row.Id, null, row.InStock ?? 0) > 0;
                }
                else
                {
                    // Quy tắc đơn vị bán: một biến thể đang bán, hoặc biến thể mặc định → bán được không cần chọn
                    var defaults = row.Variants.Where(v => v.IsDefault).ToList();
                    var sellable = row.Variants.Count == 1 ? row.Variants[0] : defaults.Count == 1 ? defaults[0] : null;
                    pr.DefaultVariantId = sellable?.Id;
                    pr.Representative = sellable ?? row.Variants.OrderBy(v => v.Price).ThenBy(v => v.Id).First();
                    pr.ListPrice = CatalogPricing.VariantListPrice(pr.Representative.Price, pr.Representative.CompareAtPrice);
                    pr.FinalPrice = pr.Representative.Price;
                    pr.PriceFrom = sellable == null && row.Variants.Select(v => v.Price).Distinct().Count() > 1;
                    foreach (var v in row.Variants)
                        pr.VariantAvailable[v.Id] = pr.Visible ? Stock(row.Id, v.Id, v.StockQuantity) : 0;
                    pr.Available = pr.VariantAvailable.Values.Any(a => a > 0);
                }
                result[row.Id] = pr;
            }
            return result;
        }

        public async Task EnrichAsync(IReadOnlyList<ProductDto> products, bool withVariants, CancellationToken ct = default)
        {
            if (products == null || products.Count == 0) return;
            var r = await RefAsync(ct);
            var priced = await LoadPricedAsync(products.Select(p => p.Id).ToList(), ct);
            foreach (var dto in products)
            {
                if (!priced.TryGetValue(dto.Id, out var pr)) continue;
                var group = r.Groups.GetValueOrDefault(pr.GroupId);
                dto.GroupCode = group?.Code;
                dto.GroupName = group?.Name;
                dto.IsFeatured = pr.Row.IsFeatured;
                dto.ListPrice = pr.ListPrice;
                dto.FinalPrice = pr.FinalPrice;
                dto.DiscountPercent = CatalogPricing.DisplayDiscountPercent(pr.ListPrice, pr.FinalPrice);
                dto.IsOnSale = pr.FinalPrice < pr.ListPrice;
                dto.IsAvailable = pr.Available;
                dto.HasVariants = pr.Row.Variants.Count > 0;
                dto.VariantCount = pr.Row.Variants.Count;
                dto.DefaultVariantId = pr.DefaultVariantId;
                dto.Sku = pr.DefaultVariantId != null ? pr.Representative!.Sku : null;
                dto.PriceFrom = pr.PriceFrom;
                if (dto.HasVariants)
                {
                    // Màn cũ tính Price × (1 − Discount/100): đưa giá niêm yết + % chính xác để ra đúng giá bán biến thể
                    dto.Price = pr.ListPrice;
                    dto.Discount = CatalogPricing.ExactDiscountPercent(pr.ListPrice, pr.FinalPrice);
                    if (!string.IsNullOrEmpty(pr.Representative?.ImageUrl) && string.IsNullOrEmpty(dto.MainImageUrl))
                        dto.MainImageUrl = pr.Representative!.ImageUrl;
                }
                var specs = BuildSpecs(pr, r);
                dto.SpecSummary = Summary(specs, r.BindingsFor(pr.GroupId, pr.Row.CategoryId));
                if (withVariants) dto.Variants = BuildVariants(pr);
            }
        }

        public async Task<List<ProductDto>> GetByIdsAsync(IReadOnlyList<int> ids, bool includeHidden, bool withVariants, CancellationToken ct = default)
        {
            var list = (ids ?? Array.Empty<int>()).Where(i => i > 0).Distinct().Take(100).ToList();
            if (list.Count == 0) return new List<ProductDto>();
            if (!includeHidden)
            {
                var visible = await FilterPubliclyVisibleAsync(list, ct);
                list = list.Where(visible.Contains).ToList();
                if (list.Count == 0) return new List<ProductDto>();
            }
            var dtos = await _db.Products.AsNoTracking().Where(p => list.Contains(p.Id))
                .ProjectTo<ProductDto>(_mapper.ConfigurationProvider).ToListAsync(ct);
            var byId = dtos.ToDictionary(d => d.Id);
            var ordered = list.Where(byId.ContainsKey).Select(i => byId[i]).ToList();
            await EnrichAsync(ordered, withVariants, ct);
            return ordered;
        }

        public async Task EnrichDetailAsync(ProductDetailDto d, CancellationToken ct = default)
        {
            var r = await RefAsync(ct);
            var priced = await LoadPricedAsync(new[] { d.Id }, ct);
            if (!priced.TryGetValue(d.Id, out var pr)) return;
            var group = r.Groups.GetValueOrDefault(pr.GroupId);
            d.GroupCode = group?.Code;
            d.GroupName = group?.Name;
            d.IsFeatured = pr.Row.IsFeatured;
            d.Breadcrumb = r.Ancestry(pr.Row.CategoryId).Select(c => new CategoryCrumbDto { Id = c.Id, Name = c.Name, Slug = c.Slug }).ToList();
            if (d.BrandId is int bid)
                d.BrandSlug = await _db.Brands.AsNoTracking().Where(b => b.Id == bid).Select(b => b.Slug).FirstOrDefaultAsync(ct);
            d.ListPrice = pr.ListPrice;
            d.FinalPrice = pr.FinalPrice;
            d.DiscountPercent = CatalogPricing.DisplayDiscountPercent(pr.ListPrice, pr.FinalPrice);
            d.IsOnSale = pr.FinalPrice < pr.ListPrice;
            d.IsAvailable = pr.Available;
            d.HasVariants = pr.Row.Variants.Count > 0;
            d.DefaultVariantId = pr.DefaultVariantId;
            d.Sku = pr.DefaultVariantId != null ? pr.Representative!.Sku : null;
            if (d.HasVariants)
            {
                d.Price = pr.ListPrice;
                d.Discount = CatalogPricing.ExactDiscountPercent(pr.ListPrice, pr.FinalPrice);
            }
            d.Variants = BuildVariants(pr);
            var bindings = r.BindingsFor(pr.GroupId, pr.Row.CategoryId);
            d.VariantAxes = pr.Row.Variants.SelectMany(v => v.Options)
                .GroupBy(o => o.AttributeId)
                .OrderBy(g => bindings.FindIndex(b => b.Attr.Id == g.Key) is var i && i >= 0 ? i : int.MaxValue).ThenBy(g => g.Key)
                .Select(g => new VariantAxisDto
                {
                    AttributeCode = g.First().AttributeCode,
                    AttributeName = g.First().AttributeName,
                    Values = g.GroupBy(o => o.ValueId).Select(x => x.First())
                        .Select(o => new VariantAxisValueDto { ValueId = o.ValueId, Value = o.Value, ValueSlug = o.Slug }).ToList(),
                }).ToList();
            d.Specs = BuildSpecs(pr, r);
            d.SpecSummary = Summary(d.Specs, bindings);
        }

        private static List<ProductVariantPublicDto> BuildVariants(Priced pr) =>
            pr.Row.Variants.Select(v =>
            {
                var list = CatalogPricing.VariantListPrice(v.Price, v.CompareAtPrice);
                return new ProductVariantPublicDto
                {
                    Id = v.Id, Sku = v.Sku, Name = v.Name, ListPrice = list, FinalPrice = v.Price,
                    DiscountPercent = CatalogPricing.DisplayDiscountPercent(list, v.Price),
                    IsDefault = v.Id == pr.DefaultVariantId,
                    IsAvailable = pr.VariantAvailable.GetValueOrDefault(v.Id) > 0,
                    ImageUrl = v.ImageUrl,
                    Options = v.Options.Select(o => new VariantOptionValueDto
                    {
                        AttributeCode = o.AttributeCode, AttributeName = o.AttributeName, ValueId = o.ValueId, Value = o.Value, ValueSlug = o.Slug,
                    }).ToList(),
                };
            }).ToList();

        // Laptop cũ: cột ProductSpecifications ↔ mã thuộc tính (mục 3.3 thiết kế)
        private static string? LegacyValue(LegacySpecRow? l, string code) => l == null ? null : code switch
        {
            "cpu" => l.CPU, "gpu" => l.GPU, "ram" => l.RAM, "ssd" => l.Storage, "man-hinh" => l.Screen,
            "pin" => l.Battery, "khoi-luong" => l.Weight, "he-dieu-hanh" => l.OS, "cong-ket-noi" => l.Ports,
            _ => null,
        };

        /// <summary>Thông số theo bộ thuộc tính của nhóm; không có dữ liệu thì bỏ (không suy đoán).</summary>
        private static List<ProductSpecItemDto> BuildSpecs(Priced pr, RefData r)
        {
            var bindings = r.BindingsFor(pr.GroupId, pr.Row.CategoryId);
            var isLaptop = pr.GroupId == r.LaptopGroupId;
            var items = new List<ProductSpecItemDto>();
            var used = new HashSet<int>();

            foreach (var b in bindings)
            {
                used.Add(b.Attr.Id);
                var item = SpecFromValues(b.Attr, pr.Row.Specs.Where(s => s.AttributeId == b.Attr.Id).ToList(), b.Template, b.Section, b.IsVariantOption);
                if (item == null && isLaptop && LegacyValue(pr.Row.Legacy, b.Attr.Code) is { Length: > 0 } legacy)
                    item = new ProductSpecItemDto
                    {
                        Code = b.Attr.Code, Name = b.Attr.Name, Section = b.Section, DataType = b.Attr.DataType, Unit = b.Attr.Unit,
                        Display = legacy.Trim(), Values = new() { legacy.Trim() }, IsVariantOption = b.IsVariantOption, Source = "legacy",
                    };
                if (item == null && b.IsVariantOption)
                {
                    var opts = pr.Row.Variants.SelectMany(v => v.Options).Where(o => o.AttributeId == b.Attr.Id)
                        .Select(o => o.Value).Distinct().ToList();
                    if (opts.Count > 0)
                        item = new ProductSpecItemDto
                        {
                            Code = b.Attr.Code, Name = b.Attr.Name, Section = b.Section, DataType = b.Attr.DataType, Unit = b.Attr.Unit,
                            Display = string.Join(", ", opts), Values = opts, IsVariantOption = true, Source = "variants",
                        };
                }
                if (item != null) items.Add(item);
            }
            // Thông số có giá trị nhưng chưa gắn vào bộ thuộc tính của nhóm: vẫn hiển thị, xếp sau
            foreach (var g in pr.Row.Specs.Where(s => !used.Contains(s.AttributeId)).GroupBy(s => s.AttributeId))
                if (r.Attributes.TryGetValue(g.Key, out var a) && SpecFromValues(a, g.ToList(), null, null, false) is { } extra)
                    items.Add(extra);
            return items;
        }

        private static ProductSpecItemDto? SpecFromValues(AttributeInfo a, List<SpecRow> values, string? template, string? section, bool isVariantOption)
        {
            if (values.Count == 0) return null;
            var item = new ProductSpecItemDto
            {
                Code = a.Code, Name = a.Name, Section = section, DataType = a.DataType, Unit = a.Unit, IsVariantOption = isVariantOption,
            };
            switch (a.DataType)
            {
                case AttributeDataTypes.Number:
                    var n = values.Select(v => v.NumberValue).FirstOrDefault(v => v != null);
                    if (n == null) return null;
                    item.NumberValue = n;
                    item.Values = new() { n.Value.ToString(CultureInfo.InvariantCulture) };
                    var num = FormatNumber(n.Value);
                    item.Display = Apply(template, num) ?? (string.IsNullOrEmpty(a.Unit) ? num
                        : a.Unit is "°" or "%" ? num + a.Unit : $"{num} {a.Unit}");
                    break;
                case AttributeDataTypes.Boolean:
                    var b = values.Select(v => v.BoolValue).FirstOrDefault(v => v != null);
                    if (b == null) return null;
                    item.BoolValue = b;
                    item.Values = new() { b.Value ? "true" : "false" };
                    item.Display = b.Value ? "Có" : "Không";
                    break;
                default: // Option, MultiOption, Text
                    var texts = values.Select(v => v.Value ?? v.TextValue).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim())
                        .Distinct().ToList();
                    if (texts.Count == 0) return null;
                    item.Values = texts;
                    item.Display = string.Join(", ", texts);
                    break;
            }
            return item;
        }

        /// <summary>Thông số ngắn cho thẻ: theo ShowOnCard + mẫu hiển thị; Boolean chỉ hiện khi đúng (dùng mẫu).</summary>
        private static List<string> Summary(List<ProductSpecItemDto> specs, List<BindingInfo> bindings)
        {
            var result = new List<string>();
            foreach (var b in bindings.Where(b => b.ShowOnCard))
            {
                var s = specs.FirstOrDefault(x => x.Code == b.Attr.Code);
                if (s == null) continue;
                string? text = s.DataType == AttributeDataTypes.Boolean
                    ? (s.BoolValue == true ? (b.Template ?? s.Name) : null)
                    : s.DataType == AttributeDataTypes.Number ? s.Display
                    : Apply(b.Template, s.Display) ?? s.Display;
                if (!string.IsNullOrWhiteSpace(text)) result.Add(text!);
                if (result.Count >= 6) break;
            }
            return result;
        }

        private static string? Apply(string? template, string value) =>
            string.IsNullOrWhiteSpace(template) || !template.Contains("{value}") ? null : template.Replace("{value}", value);

        private static string FormatNumber(decimal n) => n.ToString("#,##0.##", Vi);

        // ═══════════════════════════════════════════════════════════════ Ghép biểu thức

        private static Expression<Func<T, bool>> AndAlso<T>(Expression<Func<T, bool>> a, Expression<Func<T, bool>> b) => Combine(a, b, Expression.AndAlso);
        private static Expression<Func<T, bool>> OrElse<T>(Expression<Func<T, bool>> a, Expression<Func<T, bool>> b) => Combine(a, b, Expression.OrElse);

        private static Expression<Func<T, bool>> Combine<T>(Expression<Func<T, bool>> a, Expression<Func<T, bool>> b,
            Func<Expression, Expression, BinaryExpression> op)
        {
            var p = a.Parameters[0];
            var right = new ReplaceParameter(b.Parameters[0], p).Visit(b.Body)!;
            return Expression.Lambda<Func<T, bool>>(op(a.Body, right), p);
        }

        private sealed class ReplaceParameter : ExpressionVisitor
        {
            private readonly ParameterExpression _from, _to;
            public ReplaceParameter(ParameterExpression from, ParameterExpression to) { _from = from; _to = to; }
            protected override Expression VisitParameter(ParameterExpression node) => node == _from ? _to : base.VisitParameter(node);
        }
    }
}
