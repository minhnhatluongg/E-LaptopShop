using System;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace E_LaptopShop.Application.DTOs;

public class ProductDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Slug { get; set; } = null!;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal? Discount { get; set; }
    public int? InStock { get; set; }

    // Category
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }

    // Brand
    public int? BrandId { get; set; }
    public string? BrandName { get; set; }
    public string? BrandSlug { get; set; }

    // Ảnh chính (IsMain=true) để hiện trong list — không cần load toàn bộ gallery
    public string? MainImageUrl { get; set; }

    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public bool? IsActive { get; set; }
    public bool HasGifts { get; set; }

    // --- Specs tóm tắt — hiển thị trên product card ---
    public string? Cpu { get; set; }
    public string? Gpu { get; set; }
    public string? Ram { get; set; }
    public string? Storage { get; set; }
    public string? Screen { get; set; }
    public string? Battery { get; set; }
    public string? Weight { get; set; }

    // --- Review summary ---
    public double AverageRating { get; set; }
    public int TotalReviews { get; set; }
    public int TotalComments { get; set; }

    // ── Nhóm hàng, giá bán, biến thể (cộng thêm — server tính; màn cũ bỏ qua được) ──
    // Sản phẩm có biến thể: Price = giá niêm yết của biến thể mặc định, Discount = % chính xác (không làm tròn)
    // để công thức cũ Price × (1 − Discount/100) ra đúng FinalPrice. FinalPrice là số tiền tính khi đặt hàng.
    public string? GroupCode { get; set; }
    public string? GroupName { get; set; }
    public bool IsFeatured { get; set; }
    public decimal ListPrice { get; set; }
    public decimal FinalPrice { get; set; }
    /// <summary>Phần trăm giảm để hiển thị (số nguyên).</summary>
    public int DiscountPercent { get; set; }
    public bool IsOnSale { get; set; }
    /// <summary>Đang bán và còn hàng (không trả số tồn nội bộ ngoài InStock cũ).</summary>
    public bool IsAvailable { get; set; }
    /// <summary>SKU của biến thể mặc định (nếu có).</summary>
    public string? Sku { get; set; }
    public int? DefaultVariantId { get; set; }
    public bool HasVariants { get; set; }
    public int VariantCount { get; set; }
    /// <summary>Các biến thể có giá khác nhau → hiển thị "Từ {FinalPrice}".</summary>
    public bool PriceFrom { get; set; }
    /// <summary>Thông số ngắn cho thẻ sản phẩm, theo cấu hình ShowOnCard của nhóm.</summary>
    public List<string> SpecSummary { get; set; } = new();
    /// <summary>Chỉ có ở chi tiết theo id và batch.</summary>
    public List<ProductVariantPublicDto>? Variants { get; set; }
}
public class CreateProductRequestDto
{
    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [JsonIgnore]
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? BrandId { get; set; }
    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")]
    public decimal Price { get; set; }

    [Range(0, 100, ErrorMessage = "Discount must be between 0 and 100")]
    public decimal? Discount { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Stock must be non-negative")]
    public int InStock { get; set; } = 0;

    [Required]
    public int CategoryId { get; set; }

    public bool IsActive { get; set; } = true;
}
public class UpdateProductRequestDto
{
    [Required]
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = null!;
    public int? BrandId { get; set; }
    public string? Description { get; set; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")]
    public decimal Price { get; set; }

    [Range(0, 100, ErrorMessage = "Discount must be between 0 and 100")]
    public decimal? Discount { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Stock must be non-negative")]
    public int InStock { get; set; }

    [Required]
    public int CategoryId { get; set; }

    public bool IsActive { get; set; } = true;
}