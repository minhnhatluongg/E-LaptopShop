namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Bộ thuộc tính theo nhóm/danh mục: thuộc tính nào áp dụng, thứ tự, bắt buộc, lọc, so sánh,
    /// và có được dùng làm trục tạo biến thể hay không.
    /// CategoryId = null: áp dụng cho cả nhóm; có giá trị: chỉ danh mục đó và các danh mục con (ghi đè dòng của nhóm).
    /// POCO — xem <c>Infra/Data/Configurations/CategoryAttributeConfiguration.cs</c>.
    /// </summary>
    public class CategoryAttribute
    {
        public int Id { get; set; }
        public int GroupId { get; set; }
        public int? CategoryId { get; set; }
        public int AttributeId { get; set; }

        /// <summary>Nhóm hiển thị trong bảng thông số, ví dụ "Hiệu năng", "Kết nối".</summary>
        public string? Section { get; set; }
        public int DisplayOrder { get; set; }

        /// <summary>Thông số mô tả bắt buộc khi lưu sản phẩm qua API quản trị.</summary>
        public bool IsRequired { get; set; }
        public bool IsFilterable { get; set; }
        public bool IsComparable { get; set; } = true;
        /// <summary>Hiện trên thẻ sản phẩm (danh sách thông số tóm tắt).</summary>
        public bool ShowOnCard { get; set; }
        /// <summary>Cho phép dùng làm trục tạo biến thể bán được (màu, switch...). Giá trị nằm ở biến thể, không ở thông số mô tả.</summary>
        public bool IsVariantOption { get; set; }
        /// <summary>Mẫu hiển thị tóm tắt, ví dụ "RAM {value}", "{value} DPI". Null: "{value}{unit}".</summary>
        public string? DisplayTemplate { get; set; }

        public virtual ProductGroup Group { get; set; } = null!;
        public virtual Category? Category { get; set; }
        public virtual ProductAttribute Attribute { get; set; } = null!;
    }
}
