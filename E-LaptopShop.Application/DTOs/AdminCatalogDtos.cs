using System;
using System.Collections.Generic;

namespace E_LaptopShop.Application.DTOs
{
    // ═══════════════════════════════ Quản trị catalog đa nhóm (api/v1/admin/catalog) ═══════════════════════════════

    // ───────────────────────────── Nhóm hàng ─────────────────────────────

    public sealed class AdminProductGroupDto
    {
        public int Id { get; set; }
        /// <summary>Mã ổn định (chữ thường, không dấu, nối bằng gạch ngang). Không đổi sau khi tạo.</summary>
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
        /// <summary>Nhóm hệ thống (laptop): không ngừng hoạt động, không xóa được.</summary>
        public bool IsSystem { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        /// <summary>Số danh mục gán trực tiếp vào nhóm (GroupId), chưa xóa.</summary>
        public int CategoryCount { get; set; }
        /// <summary>Số dòng bộ thuộc tính (CategoryAttributes) của nhóm.</summary>
        public int AttributeCount { get; set; }
    }

    public sealed class CreateProductGroupRequest
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public int? DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class UpdateProductGroupRequest
    {
        /// <summary>Không bắt buộc. Nếu gửi phải trùng mã hiện tại (mã không đổi được).</summary>
        public string? Code { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string? Icon { get; set; }
        /// <summary>Null: giữ nguyên.</summary>
        public int? DisplayOrder { get; set; }
        /// <summary>Null: giữ nguyên.</summary>
        public bool? IsActive { get; set; }
    }

    public sealed class SetActiveRequest
    {
        public bool IsActive { get; set; }
    }

    // ───────────────────────────── Bộ thuộc tính (CategoryAttributes) ─────────────────────────────

    public sealed class CategoryAttributeBindingDto
    {
        public int Id { get; set; }
        public int GroupId { get; set; }
        /// <summary>Null: dòng cấp nhóm. Có giá trị: dòng riêng của danh mục (đè dòng cấp nhóm cho danh mục đó và con của nó).</summary>
        public int? CategoryId { get; set; }
        public int AttributeId { get; set; }
        public string AttributeCode { get; set; } = "";
        public string AttributeName { get; set; } = "";
        public string DataType { get; set; } = "";
        public string? Unit { get; set; }
        public string? Section { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsRequired { get; set; }
        public bool IsFilterable { get; set; }
        public bool IsComparable { get; set; }
        public bool ShowOnCard { get; set; }
        public bool IsVariantOption { get; set; }
        public string? DisplayTemplate { get; set; }
    }

    public sealed class AttributeSetDto
    {
        public int GroupId { get; set; }
        public string GroupCode { get; set; } = "";
        public int? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        /// <summary>Các dòng đúng phạm vi (nhóm, danh mục?) — là thứ PUT thay thế.</summary>
        public List<CategoryAttributeBindingDto> Items { get; set; } = new();
        /// <summary>Bộ thuộc tính hiệu lực của danh mục (dòng nhóm + dòng của tổ tiên + dòng riêng, dòng gần nhất thắng). Chỉ có khi truyền categoryId.</summary>
        public List<CategoryAttributeBindingDto>? Effective { get; set; }
    }

    public sealed class AttributeBindingInput
    {
        /// <summary>Id hoặc mã (slug) của thuộc tính — một trong hai.</summary>
        public int? AttributeId { get; set; }
        public string? AttributeCode { get; set; }
        public string? Section { get; set; }
        /// <summary>Null: theo thứ tự trong danh sách (1, 2, 3...).</summary>
        public int? DisplayOrder { get; set; }
        public bool IsRequired { get; set; }
        public bool IsFilterable { get; set; }
        public bool IsComparable { get; set; } = true;
        public bool ShowOnCard { get; set; }
        public bool IsVariantOption { get; set; }
        /// <summary>Tối đa 100 ký tự, chỉ dùng placeholder {value}. Ví dụ "RAM {value}", "{value} DPI".</summary>
        public string? DisplayTemplate { get; set; }
    }

    public sealed class ReplaceAttributeSetRequest
    {
        public List<AttributeBindingInput> Items { get; set; } = new();
    }

    // ───────────────────────────── Thông số sản phẩm (ProductSpecValues) ─────────────────────────────

    /// <summary>
    /// Một thông số. Chỉ điền trường đúng kiểu thuộc tính: Text → text; Number → number; Boolean → bool;
    /// Option → đúng 1 giá trị (valueIds hoặc valueSlugs); MultiOption → ≥ 1 giá trị.
    /// Không điền trường giá trị nào (hoặc text rỗng / danh sách rỗng) = bỏ trống thông số đó.
    /// </summary>
    public sealed class ProductSpecInput
    {
        public int? AttributeId { get; set; }
        public string? AttributeCode { get; set; }
        public List<int>? ValueIds { get; set; }
        public List<string>? ValueSlugs { get; set; }
        public string? Text { get; set; }
        public decimal? Number { get; set; }
        public bool? Bool { get; set; }
    }

    public sealed class AttributeOptionDto
    {
        public int Id { get; set; }
        public string Value { get; set; } = "";
        public string? Slug { get; set; }
        public int DisplayOrder { get; set; }
    }

    public sealed class AdminSpecAttributeDto
    {
        public int AttributeId { get; set; }
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string DataType { get; set; } = "";
        public string? Unit { get; set; }
        public decimal? MinValue { get; set; }
        public decimal? MaxValue { get; set; }
        public string? Section { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsRequired { get; set; }
        public bool IsVariantOption { get; set; }
        public string? DisplayTemplate { get; set; }
        /// <summary>Thuộc bộ thuộc tính hiệu lực của sản phẩm. False: giá trị cũ của thuộc tính không còn trong bộ (sẽ bị xóa khi PUT).</summary>
        public bool Bound { get; set; } = true;
        /// <summary>Giá trị hợp lệ (Option/MultiOption).</summary>
        public List<AttributeOptionDto> Options { get; set; } = new();
        public bool HasValue { get; set; }
        public List<int> ValueIds { get; set; } = new();
        public List<string> ValueSlugs { get; set; } = new();
        /// <summary>Giá trị hiển thị của Option/MultiOption.</summary>
        public List<string> Values { get; set; } = new();
        public string? Text { get; set; }
        public decimal? Number { get; set; }
        public bool? Bool { get; set; }
        /// <summary>Laptop cũ: giá trị đang lấy từ ProductSpecifications khi chưa có ProductSpecValues (gợi ý để nhập lại).</summary>
        public string? LegacyValue { get; set; }
    }

    public sealed class AdminProductSpecsDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int? CategoryId { get; set; }
        public int GroupId { get; set; }
        public string GroupCode { get; set; } = "";
        public List<AdminSpecAttributeDto> Attributes { get; set; } = new();
        /// <summary>Giá trị đã lưu nhưng thuộc tính không còn trong bộ của nhóm/danh mục (ví dụ sau khi đổi danh mục).</summary>
        public List<AdminSpecAttributeDto> UnboundValues { get; set; } = new();
        /// <summary>Mã các thuộc tính bắt buộc còn thiếu.</summary>
        public List<string> MissingRequired { get; set; } = new();
    }

    // ───────────────────────────── Giá, khuyến mãi, nổi bật ─────────────────────────────

    public sealed class VariantPriceInput
    {
        public int Id { get; set; }
        /// <summary>Giá bán cuối.</summary>
        public decimal Price { get; set; }
        /// <summary>Giá niêm yết (gạch ngang). Null hoặc ≤ 0: bỏ. Phải ≥ Price.</summary>
        public decimal? CompareAtPrice { get; set; }
    }

    /// <summary>
    /// Sản phẩm không có biến thể đang bán: listPrice (giá niêm yết) và/hoặc discountPercent (0–100, tối đa 2 chữ số thập phân).
    /// Sản phẩm có biến thể: variants[{id, price, compareAtPrice}] — Products.Price/Discount tự đồng bộ theo biến thể mặc định.
    /// </summary>
    public sealed class UpdateProductPricingRequest
    {
        public decimal? ListPrice { get; set; }
        public decimal? DiscountPercent { get; set; }
        public List<VariantPriceInput>? Variants { get; set; }
    }

    public sealed class VariantPricingDto
    {
        public int Id { get; set; }
        public string Sku { get; set; } = "";
        public string? Name { get; set; }
        public decimal Price { get; set; }
        public decimal? CompareAtPrice { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ProductPricingDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        /// <summary>Có biến thể đang bán → giá lấy theo biến thể.</summary>
        public bool HasVariants { get; set; }
        /// <summary>Products.Price (giá niêm yết; với sản phẩm có biến thể là bản sao của biến thể mặc định).</summary>
        public decimal ListPrice { get; set; }
        /// <summary>Products.Discount (%).</summary>
        public decimal DiscountPercent { get; set; }
        /// <summary>Giá bán cuối của đơn vị bán mặc định.</summary>
        public decimal FinalPrice { get; set; }
        public bool IsFeatured { get; set; }
        public List<VariantPricingDto> Variants { get; set; } = new();
    }

    public sealed class SetFeaturedRequest
    {
        public bool IsFeatured { get; set; }
    }

    public sealed class ProductFeaturedDto
    {
        public int ProductId { get; set; }
        public bool IsFeatured { get; set; }
    }

    // ───────────────────────────── Biến thể ─────────────────────────────

    public sealed class VariantDeleteResultDto
    {
        public int VariantId { get; set; }
        /// <summary>True: đã xóa hẳn. False: đã chuyển sang ngừng bán (IsActive = false).</summary>
        public bool Deleted { get; set; }
        public bool Deactivated { get; set; }
        /// <summary>Lý do không xóa hẳn được (đã có đơn hàng, đang trong giỏ, có lịch sử kho...).</summary>
        public List<string> Reasons { get; set; } = new();
        public string Message { get; set; } = "";
    }
}
