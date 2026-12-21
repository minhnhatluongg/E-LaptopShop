using System.ComponentModel.DataAnnotations;

namespace E_LaptopShop.Application.DTOs
{
    // ─── Attribute / Value DTOs ────────────────────────────────────────────────

    public class ProductAttributeDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public bool IsActive { get; set; }
        /// <summary>Text | Number | Boolean | Option | MultiOption.</summary>
        public string DataType { get; set; } = "Option";
        public string? Unit { get; set; }
        public string? Description { get; set; }
        public decimal? MinValue { get; set; }
        public decimal? MaxValue { get; set; }
        public List<ProductAttributeValueDto> Values { get; set; } = new();
    }

    public class ProductAttributeValueDto
    {
        public int Id { get; set; }
        public int AttributeId { get; set; }
        public string AttributeName { get; set; } = null!;
        /// <summary>Mã (slug) của thuộc tính.</summary>
        public string? AttributeCode { get; set; }
        public string Value { get; set; } = null!;
        /// <summary>Khóa ổn định dùng trong bộ lọc. Null với dữ liệu cũ.</summary>
        public string? Slug { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class CreateAttributeDto
    {
        [Required] [MaxLength(100)] public string Name { get; set; } = null!;
        /// <summary>Mã thuộc tính (chữ thường, không dấu). Bỏ trống: sinh từ Name. Được chuẩn hóa về dạng slug.</summary>
        [MaxLength(100)] public string? Slug { get; set; }
        public bool IsActive { get; set; } = true;
        /// <summary>Text | Number | Boolean | Option | MultiOption. Mặc định Option (tương thích cũ).</summary>
        public string? DataType { get; set; }
        public string? Unit { get; set; }
        public string? Description { get; set; }
        /// <summary>Chỉ cho kiểu Number.</summary>
        public decimal? MinValue { get; set; }
        public decimal? MaxValue { get; set; }
    }

    /// <summary>
    /// Sửa thuộc tính. Name/Slug/DataType/IsActive: null = giữ nguyên.
    /// Unit/Description/MinValue/MaxValue: thay theo giá trị gửi lên (null = xóa).
    /// Đổi DataType khi thuộc tính đã có thông số sản phẩm → 409.
    /// </summary>
    public class UpdateAttributeDto
    {
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? DataType { get; set; }
        public string? Unit { get; set; }
        public string? Description { get; set; }
        public decimal? MinValue { get; set; }
        public decimal? MaxValue { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CreateAttributeValueDto
    {
        [Required] [MaxLength(100)] public string Value { get; set; } = null!;
        public int DisplayOrder { get; set; } = 0;
        /// <summary>Khóa lọc ASCII. Bỏ trống: sinh từ Value (thêm hậu tố -2, -3... nếu trùng). Gửi slug đã tồn tại trong thuộc tính → 409.</summary>
        [MaxLength(120)] public string? Slug { get; set; }
    }

    /// <summary>Sửa giá trị thuộc tính. Null = giữ nguyên; Slug = "" → sinh lại từ Value.</summary>
    public class UpdateAttributeValueDto
    {
        public string? Value { get; set; }
        public string? Slug { get; set; }
        public int? DisplayOrder { get; set; }
    }

    // ─── Variant DTOs ─────────────────────────────────────────────────────────

    public class ProductVariantDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string SKU { get; set; } = null!;
        /// <summary>Giá bán cuối của biến thể.</summary>
        public decimal Price { get; set; }
        /// <summary>Giá niêm yết (gạch ngang).</summary>
        public decimal? CompareAtPrice { get; set; }
        /// <summary>Giá vốn — chỉ trả cho người có quyền xem sản phẩm quản trị.</summary>
        public decimal? CostPrice { get; set; }
        /// <summary>Tồn của biến thể (theo dòng Inventories của biến thể nếu có).</summary>
        public int StockQuantity { get; set; }
        public string? Barcode { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? Name { get; set; }
        public int? ImageId { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsDefault { get; set; }
        public int DisplayOrder { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>Danh sách giá trị attribute (RAM: 16GB, SSD: 512GB, ...).</summary>
        public List<ProductAttributeValueDto> Attributes { get; set; } = new();

        /// <summary>Nhãn tổng hợp để hiện trong UI: "16GB / 512GB".</summary>
        public string AttributeLabel =>
            string.Join(" / ", Attributes.OrderBy(a => a.AttributeName).Select(a => a.Value));

        /// <summary>Tên hiển thị: Name nếu có, ngược lại AttributeLabel, cuối cùng SKU.</summary>
        public string DisplayName =>
            !string.IsNullOrWhiteSpace(Name) ? Name! : (Attributes.Count > 0 ? AttributeLabel : SKU);
    }

    public class CreateVariantDto
    {
        [Required] public string SKU { get; set; } = null!;
        /// <summary>Giá bán cuối.</summary>
        public decimal Price { get; set; }
        /// <summary>Giá niêm yết, phải ≥ Price (null hoặc ≤ 0: không có).</summary>
        public decimal? CompareAtPrice { get; set; }
        public decimal? CostPrice { get; set; }
        /// <summary>Tồn đầu kỳ: tạo dòng Inventories của biến thể + một dòng lịch sử kho (+SL, Manual). Sau đó đổi tồn qua điều chỉnh kho.</summary>
        public int StockQuantity { get; set; } = 0;
        public string? Barcode { get; set; }
        public bool IsActive { get; set; } = true;
        public List<int> AttributeValueIds { get; set; } = new();
        public string? Name { get; set; }
        /// <summary>Ảnh của chính sản phẩm này.</summary>
        public int? ImageId { get; set; }
        /// <summary>Mỗi sản phẩm một biến thể mặc định: đặt true sẽ bỏ mặc định của biến thể khác.</summary>
        public bool IsDefault { get; set; }
        public int DisplayOrder { get; set; }
    }

    /// <summary>
    /// Sửa biến thể (null = giữ nguyên). Quy ước xóa: Name = "" → bỏ tên; Barcode = "" → bỏ barcode;
    /// ImageId = 0 → bỏ ảnh; CompareAtPrice ≤ 0 → bỏ giá niêm yết.
    /// StockQuantity khác tồn hiện tại → ghi một phiếu điều chỉnh kho (Adjustment, Manual) qua sổ kho; cần thêm quyền inventory.adjust.
    /// </summary>
    public class UpdateVariantDto
    {
        public string? SKU { get; set; }
        public decimal? Price { get; set; }
        public decimal? CompareAtPrice { get; set; }
        public decimal? CostPrice { get; set; }
        public int? StockQuantity { get; set; }
        public string? Barcode { get; set; }
        public bool? IsActive { get; set; }
        public string? Name { get; set; }
        public int? ImageId { get; set; }
        public bool? IsDefault { get; set; }
        public int? DisplayOrder { get; set; }
        /// <summary>Thay bộ giá trị thuộc tính của biến thể (null = giữ nguyên).</summary>
        public List<int>? AttributeValueIds { get; set; }
    }

    // ─── Matrix Generator ─────────────────────────────────────────────────────

    /// <summary>
    /// Request để tự động sinh biến thể: chọn tổ hợp attribute value IDs.
    /// Ví dụ: ram=[1,2] x ssd=[3,4] → 4 biến thể.
    /// </summary>
    public class GenerateVariantMatrixDto
    {
        /// <summary>
        /// List các nhóm attribute value IDs. Mỗi phần tử = 1 trục biến thể.
        /// [[ramValue16Id, ramValue32Id], [ssd512Id, ssd1TBId]] → Cartesian product.
        /// </summary>
        public List<List<int>> AttributeGroups { get; set; } = new();

        /// <summary>Prefix cho auto-generated SKU. Ví dụ: "LAP-MAC-M3"</summary>
        public string? SkuPrefix { get; set; }

        /// <summary>Giá mặc định cho tất cả variants. Admin có thể sửa sau.</summary>
        public decimal DefaultPrice { get; set; }

        /// <summary>Số lượng kho mặc định.</summary>
        public int DefaultStock { get; set; } = 10;
    }

    /// <summary>Preview 1 variant trong matrix (trước khi confirm save).</summary>
    public class VariantPreviewDto
    {
        public string SKU { get; set; } = null!;
        public List<ProductAttributeValueDto> Attributes { get; set; } = new();
        public string AttributeLabel { get; set; } = null!;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public List<int> AttributeValueIds { get; set; } = new();
    }

    /// <summary>Bulk save variants sau khi preview (admin đã điều chỉnh giá/stock).</summary>
    public class BulkSaveVariantsDto
    {
        public List<CreateVariantDto> Variants { get; set; } = new();
        /// <summary>
        /// Bỏ các biến thể hiện có trước khi tạo: biến thể chưa từng bán/chưa có trong giỏ/không có lịch sử kho bị xóa hẳn,
        /// còn lại chuyển sang ngừng bán (giữ SKU — không dùng lại được SKU đó).
        /// </summary>
        public bool ClearExisting { get; set; } = false;
    }
}
