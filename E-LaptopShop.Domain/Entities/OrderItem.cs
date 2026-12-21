using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Domain.Entities;

public partial class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    /// <summary>Biến thể đã bán. Null: sản phẩm không có biến thể hoặc đơn cũ.</summary>
    public int? VariantId { get; set; }
    /// <summary>Snapshot tên sản phẩm tại thời điểm đặt.</summary>
    public string? ProductName { get; set; }
    /// <summary>Snapshot tên biến thể tại thời điểm đặt, ví dụ "Màu sắc: Đen · Switch: Red".</summary>
    public string? VariantName { get; set; }
    /// <summary>Snapshot giá niêm yết tại thời điểm đặt (UnitPrice là giá bán cuối).</summary>
    public decimal? ListPrice { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; } = 0;
    public decimal DiscountAmount { get; set; } = 0;
    public decimal DiscountPercent { get; set; } = 0;
    public decimal TaxAmount { get; set; } = 0;
    public decimal SubTotal { get; set; }
    public string? SKU { get; set; }
    public string? SerialNumber { get; set; }
    public string Status { get; set; } = "Pending";
    public string? Notes { get; set; }
    public virtual Order Order { get; set; } = null!;
    public virtual Product Product { get; set; } = null!;
    public virtual ProductVariant? Variant { get; set; }
    public virtual ICollection<ReturnRequest> ReturnRequests { get; set; } = new List<ReturnRequest>();
}
