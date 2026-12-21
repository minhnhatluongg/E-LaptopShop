namespace E_LaptopShop.Application.DTOs
{
    // ─────────────────────────────────────────────────────────────── Sản phẩm: phần cộng thêm

    /// <summary>Một biến thể đang bán (không có giá vốn, không có số tồn nội bộ).</summary>
    public sealed class ProductVariantPublicDto
    {
        public int Id { get; set; }
        public string Sku { get; set; } = "";
        public string? Name { get; set; }
        /// <summary>Giá niêm yết (CompareAtPrice, hoặc bằng giá bán khi không giảm).</summary>
        public decimal ListPrice { get; set; }
        /// <summary>Giá bán cuối — đúng số tiền tính khi đặt hàng.</summary>
        public decimal FinalPrice { get; set; }
        public int DiscountPercent { get; set; }
        public bool IsDefault { get; set; }
        public bool IsAvailable { get; set; }
        public string? ImageUrl { get; set; }
        public List<VariantOptionValueDto> Options { get; set; } = new();
    }

    public sealed class VariantOptionValueDto
    {
        public string AttributeCode { get; set; } = "";
        public string AttributeName { get; set; } = "";
        public int ValueId { get; set; }
        public string Value { get; set; } = "";
        public string? ValueSlug { get; set; }
    }

    /// <summary>Một trục chọn phiên bản (vd. Màu sắc, Switch) và các giá trị đang có trong biến thể đang bán.</summary>
    public sealed class VariantAxisDto
    {
        public string AttributeCode { get; set; } = "";
        public string AttributeName { get; set; } = "";
        public List<VariantAxisValueDto> Values { get; set; } = new();
    }

    public sealed class VariantAxisValueDto
    {
        public int ValueId { get; set; }
        public string Value { get; set; } = "";
        public string? ValueSlug { get; set; }
    }

    /// <summary>Thông số có cấu trúc theo bộ thuộc tính của nhóm.</summary>
    public sealed class ProductSpecItemDto
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Section { get; set; }
        public string DataType { get; set; } = "";
        public string? Unit { get; set; }
        /// <summary>Chuỗi hiển thị đã định dạng (số kiểu vi-VN, mẫu hiển thị của nhóm).</summary>
        public string Display { get; set; } = "";
        /// <summary>Giá trị gốc dạng chuỗi (Option: tên giá trị; Number: số; Boolean: true/false).</summary>
        public List<string> Values { get; set; } = new();
        public decimal? NumberValue { get; set; }
        public bool? BoolValue { get; set; }
        public bool IsVariantOption { get; set; }
        /// <summary>spec = ProductSpecValues; legacy = cột ProductSpecifications cũ; variants = gom từ các biến thể.</summary>
        public string Source { get; set; } = "spec";
    }

    public sealed class CategoryCrumbDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Slug { get; set; } = "";
    }

    // ─────────────────────────────────────────────────────────────── Nhóm, danh mục

    public sealed class ProductGroupDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public int DisplayOrder { get; set; }
        /// <summary>Số sản phẩm đang bán (công khai) trong nhóm.</summary>
        public int ProductCount { get; set; }
    }

    public sealed class CategoryNodeDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Slug { get; set; } = "";
        public int? ParentId { get; set; }
        public string? GroupCode { get; set; }
        public int DisplayOrder { get; set; }
        /// <summary>Số sản phẩm đang bán của danh mục và các danh mục con.</summary>
        public int ProductCount { get; set; }
        public List<CategoryNodeDto> Children { get; set; } = new();
    }

    public sealed class GroupCategoryTreeDto
    {
        public ProductGroupDto Group { get; set; } = new();
        public List<CategoryNodeDto> Categories { get; set; } = new();
    }

    // ─────────────────────────────────────────────────────────────── Bộ lọc

    public sealed class CatalogFiltersDto
    {
        public string GroupCode { get; set; } = "";
        public int? CategoryId { get; set; }
        public int TotalProducts { get; set; }
        public PriceRangeDto Price { get; set; } = new();
        public List<FilterBrandDto> Brands { get; set; } = new();
        public List<FilterAttributeDto> Attributes { get; set; } = new();
    }

    public sealed class PriceRangeDto
    {
        /// <summary>Theo giá bán cuối (dùng với finalPriceMin/finalPriceMax).</summary>
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
    }

    public sealed class FilterBrandDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Slug { get; set; }
        public int Count { get; set; }
    }

    public sealed class FilterAttributeDto
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string DataType { get; set; } = "";
        public string? Unit { get; set; }
        public string? Section { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsVariantOption { get; set; }
        /// <summary>Option/MultiOption/Boolean: các lựa chọn kèm số sản phẩm. Key dùng trong attr=code:key.</summary>
        public List<FilterOptionDto> Options { get; set; } = new();
        /// <summary>Number: khoảng giá trị đang có. Lọc bằng attr=code:min-max.</summary>
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
    }

    public sealed class FilterOptionDto
    {
        /// <summary>Slug của giá trị (hoặc Id nếu giá trị chưa có slug; Boolean: true/false).</summary>
        public string Key { get; set; } = "";
        public int? ValueId { get; set; }
        public string Value { get; set; } = "";
        public int Count { get; set; }
    }

    // ─────────────────────────────────────────────────────────────── Tìm nhanh, so sánh, trang chủ

    public sealed class QuickSearchResultDto
    {
        public string Query { get; set; } = "";
        public List<QuickSearchItemDto> Items { get; set; } = new();
        /// <summary>Số kết quả theo nhóm (để gợi ý "Xem tất cả trong Bàn phím").</summary>
        public List<QuickSearchGroupDto> Groups { get; set; } = new();
    }

    public sealed class QuickSearchItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Slug { get; set; } = "";
        public string? GroupCode { get; set; }
        public string? GroupName { get; set; }
        public string? ImageUrl { get; set; }
        public decimal ListPrice { get; set; }
        public decimal FinalPrice { get; set; }
        public int DiscountPercent { get; set; }
        public bool IsAvailable { get; set; }
    }

    public sealed class QuickSearchGroupDto
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public int Count { get; set; }
    }

    public sealed class CompareResultDto
    {
        public string GroupCode { get; set; } = "";
        public string GroupName { get; set; } = "";
        public List<ProductDto> Products { get; set; } = new();
        public List<CompareRowDto> Rows { get; set; } = new();
    }

    public sealed class CompareRowDto
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Section { get; set; }
        public string? Unit { get; set; }
        /// <summary>Giá trị khác nhau giữa các sản phẩm (bỏ qua ô thiếu).</summary>
        public bool IsDifferent { get; set; }
        public List<CompareCellDto> Values { get; set; } = new();
    }

    public sealed class CompareCellDto
    {
        public int ProductId { get; set; }
        /// <summary>Null khi sản phẩm chưa có thông số này (IsMissing = true) — không suy đoán.</summary>
        public string? Display { get; set; }
        public bool IsMissing { get; set; }
    }

    public sealed class CatalogHomeDto
    {
        public DateTime GeneratedAt { get; set; }
        public int Days { get; set; }
        public List<BannerDto> Banners { get; set; } = new();
        public List<HomeGroupSectionDto> Groups { get; set; } = new();
        public HomeSectionDto Featured { get; set; } = new();
        public HomeSectionDto OnSale { get; set; } = new();
        public HomeSectionDto BestSellers { get; set; } = new();
    }

    public sealed class HomeGroupSectionDto
    {
        public ProductGroupDto Group { get; set; } = new();
        public List<ProductDto> Products { get; set; } = new();
    }

    public sealed class HomeSectionDto
    {
        public string Key { get; set; } = "";
        /// <summary>Tiêu đề đúng với nguồn dữ liệu thật (vd. không gọi "Bán chạy" khi đang dùng hàng nổi bật bù vào).</summary>
        public string Title { get; set; } = "";
        /// <summary>bestseller | featured | newest | onsale — nguồn chính của mục.</summary>
        public string Source { get; set; } = "";
        public List<HomeItemDto> Items { get; set; } = new();
    }

    public sealed class HomeItemDto
    {
        /// <summary>Nguồn của từng sản phẩm (mục bán chạy có thể được bù bằng featured/newest).</summary>
        public string Source { get; set; } = "";
        /// <summary>Số lượng đã bán trong khoảng thời gian (chỉ khi Source = bestseller).</summary>
        public int? SoldQuantity { get; set; }
        public ProductDto Product { get; set; } = new();
    }
}
