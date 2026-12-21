using System;
using System.Collections.Generic;

namespace E_LaptopShop.Domain.Entities;

public partial class ProductVariant
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public string SKU { get; set; } = null!;

    /// <summary>Giá bán cuối của biến thể (đã gồm khuyến mãi). Không áp thêm Product.Discount.</summary>
    public decimal Price { get; set; }

    /// <summary>Giá niêm yết (gạch ngang). Null hoặc bằng Price: không khuyến mãi.</summary>
    public decimal? CompareAtPrice { get; set; }

    /// <summary>Giá vốn — nội bộ, không trả ở API công khai.</summary>
    public decimal? CostPrice { get; set; }

    /// <summary>Bản sao tồn của dòng Inventories (VariantId = Id). Nguồn sự thật là Inventories.CurrentStock.</summary>
    public int StockQuantity { get; set; }

    public string? Barcode { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Tên hiển thị của biến thể, ví dụ "Red switch". Null: ghép từ các giá trị thuộc tính.</summary>
    public string? Name { get; set; }
    /// <summary>Ảnh riêng của biến thể (thuộc cùng sản phẩm).</summary>
    public int? ImageId { get; set; }
    /// <summary>Biến thể mặc định (SKU chính) khi người mua chưa chọn.</summary>
    public bool IsDefault { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public virtual ProductImage? Image { get; set; }
    public virtual ICollection<Inventory> Inventories { get; set; } = new List<Inventory>();

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<ProductAttributeValue> AttributeValue { get; set; } = new List<ProductAttributeValue>();

    // Navigation
    public virtual Product Product { get; set; } = null!;
}
