using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>Tham số tìm/lọc sản phẩm (GetAllProducts). Giữ nghĩa cũ của các tham số đã có.</summary>
    public sealed class CatalogProductSearch
    {
        /// <summary>Mã nhóm (laptop, pc, ghe-gaming, chuot, ban-phim) hoặc "all".</summary>
        public string? Group { get; init; }
        public int? CategoryId { get; init; }
        /// <summary>Gồm cả danh mục con của CategoryId.</summary>
        public bool IncludeSubcategories { get; init; }
        public int? BrandId { get; init; }
        /// <summary>Không phân biệt hoa thường và dấu tiếng Việt (kể cả đ/d); nhiều từ = phải khớp đủ các từ.</summary>
        public string? Search { get; init; }
        /// <summary>Nghĩa cũ: lọc theo giá niêm yết Products.Price.</summary>
        public decimal? MinPrice { get; init; }
        public decimal? MaxPrice { get; init; }
        /// <summary>Lọc theo giá bán cuối.</summary>
        public decimal? FinalPriceMin { get; init; }
        public decimal? FinalPriceMax { get; init; }
        public bool? InStock { get; init; }
        public bool? OnSale { get; init; }
        public bool? IsActive { get; init; }
        public decimal? MinDiscount { get; init; }
        public decimal? MaxDiscount { get; init; }
        /// <summary>Mỗi phần tử: "ma-thuoc-tinh:khoa1,khoa2" (Option), "ma-so:min-max" (Number), "ma:true" (Boolean).</summary>
        public IReadOnlyList<string> Attr { get; init; } = Array.Empty<string>();
        public string? SortBy { get; init; }
        public bool IsAscending { get; init; } = true;
        public int PageNumber { get; init; } = 1;
        public int PageSize { get; init; } = 10;
        /// <summary>Người gọi có quyền products.view (được xem sản phẩm ẩn, mặc định mọi nhóm).</summary>
        public bool CallerIsStaff { get; init; }
    }

    /// <summary>
    /// Đọc catalog đa nhóm: tìm/lọc sản phẩm, gắn nhóm + giá bán cuối + biến thể + thông số, cây danh mục,
    /// bộ lọc theo nhóm, tìm nhanh, gợi ý, so sánh, trang chủ. Sản phẩm/danh mục/nhóm ẩn không lộ ra với khách.
    /// </summary>
    public interface ICatalogService
    {
        Task<PagedResult<ProductDto>> SearchProductsAsync(CatalogProductSearch search, CancellationToken ct = default);

        /// <summary>Gắn phần cộng thêm vào ProductDto (nhóm, giá, biến thể khi withVariants, thông số tóm tắt).</summary>
        Task EnrichAsync(IReadOnlyList<ProductDto> products, bool withVariants, CancellationToken ct = default);

        Task EnrichDetailAsync(ProductDetailDto detail, CancellationToken ct = default);

        /// <summary>Nhiều sản phẩm theo Id (giữ thứ tự, tối đa 100) — một truy vấn. includeHidden=false: bỏ sản phẩm ẩn.</summary>
        Task<List<ProductDto>> GetByIdsAsync(IReadOnlyList<int> ids, bool includeHidden, bool withVariants, CancellationToken ct = default);

        /// <summary>Sản phẩm, danh mục (cả cha), nhóm đều đang hoạt động.</summary>
        Task<bool> IsPubliclyVisibleAsync(int productId, CancellationToken ct = default);
        Task<IReadOnlySet<int>> FilterPubliclyVisibleAsync(IEnumerable<int> productIds, CancellationToken ct = default);

        Task<List<ProductGroupDto>> GetGroupsAsync(CancellationToken ct = default);
        Task<List<GroupCategoryTreeDto>> GetCategoryTreeAsync(string? group, CancellationToken ct = default);
        Task<CatalogFiltersDto> GetFiltersAsync(string group, int? categoryId, bool includeSubcategories, CancellationToken ct = default);
        Task<QuickSearchResultDto> QuickSearchAsync(string query, string? group, int limit, CancellationToken ct = default);
        Task<List<ProductDto>> GetRelatedAsync(int productId, int limit, CancellationToken ct = default);
        Task<CompareResultDto> CompareAsync(IReadOnlyList<int> productIds, CancellationToken ct = default);
        Task<CatalogHomeDto> GetHomeAsync(int days, int limit, CancellationToken ct = default);
    }
}
