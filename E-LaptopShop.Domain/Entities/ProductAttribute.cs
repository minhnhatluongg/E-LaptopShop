using System;
using System.Collections.Generic;

namespace E_LaptopShop.Domain.Entities;

public partial class ProductAttribute
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Slug { get; set; } = null!;

    public bool IsActive { get; set; }

    /// <summary>Text | Number | Boolean | Option | MultiOption (xem AttributeDataTypes).</summary>
    public string DataType { get; set; } = "Option";
    /// <summary>Đơn vị hiển thị, ví dụ "DPI", "kg", "°".</summary>
    public string? Unit { get; set; }
    public string? Description { get; set; }
    /// <summary>Giới hạn hợp lệ cho kiểu Number.</summary>
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }

    public virtual ICollection<CategoryAttribute> CategoryAttributes { get; set; } = new List<CategoryAttribute>();

    public virtual ICollection<ProductAttributeValue> ProductAttributeValues { get; set; } = new List<ProductAttributeValue>();
}
