using System;
using System.Collections.Generic;

namespace E_LaptopShop.Domain.Entities;

public partial class Post
{
    public int Id { get; set; }

    public int? AuthorUserId { get; set; }

    public string Title { get; set; } = null!;

    public string Slug { get; set; } = null!;

    public string? Excerpt { get; set; }

    public string? Content { get; set; }

    public string? CoverImageUrl { get; set; }

    /// <summary>Chuyên mục: "Giới thiệu", "Tư vấn chọn máy", "Tin công nghệ", "Khuyến mãi", "Hướng dẫn"...</summary>
    public string? Category { get; set; }

    /// <summary>Bài nổi bật (hiện ở đầu trang blog / trang chủ).</summary>
    public bool IsFeatured { get; set; }

    public string Status { get; set; } = null!;

    public DateTime? PublishedAt { get; set; }

    public int ViewCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public virtual User? Author { get; set; }
}
