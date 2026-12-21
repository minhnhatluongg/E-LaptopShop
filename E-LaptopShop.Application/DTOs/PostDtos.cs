using System;
using System.Collections.Generic;

namespace E_LaptopShop.Application.DTOs
{
    public static class PostStatuses
    {
        public const string Draft = "DRAFT";
        /// <summary>Chờ duyệt (người viết không có quyền đăng).</summary>
        public const string Pending = "PENDING";
        public const string Published = "PUBLISHED";
        /// <summary>Đã gỡ khỏi trang công khai.</summary>
        public const string Hidden = "HIDDEN";

        public static readonly string[] All = { Draft, Pending, Published, Hidden };
    }

    public class PostListItemDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Slug { get; set; } = "";
        public string? Excerpt { get; set; }
        public string? CoverImageUrl { get; set; }
        public string? Category { get; set; }
        public bool IsFeatured { get; set; }
        public string Status { get; set; } = "";
        public int? AuthorUserId { get; set; }
        public string? AuthorName { get; set; }
        public string? AuthorAvatarUrl { get; set; }
        public DateTime? PublishedAt { get; set; }
        public int ViewCount { get; set; }
        public int ReadingMinutes { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class PostDetailDto : PostListItemDto
    {
        /// <summary>HTML đã được làm sạch (sanitize) phía server.</summary>
        public string? Content { get; set; }
        public List<PostListItemDto> Related { get; set; } = new();
    }

    public class PostQuery
    {
        public string? Search { get; set; }
        public string? Category { get; set; }
        /// <summary>Chỉ dùng ở trang quản trị.</summary>
        public string? Status { get; set; }
        /// <summary>Chỉ bài của tôi (trang quản trị).</summary>
        public bool Mine { get; set; }
        public bool? Featured { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 12;
    }

    public class UpsertPostRequest
    {
        public string Title { get; set; } = "";
        /// <summary>Để trống → sinh từ tiêu đề.</summary>
        public string? Slug { get; set; }
        public string? Excerpt { get; set; }
        public string? Content { get; set; }
        public string? CoverImageUrl { get; set; }
        public string? Category { get; set; }
        public bool IsFeatured { get; set; }
    }

    public class ChangePostStatusRequest
    {
        /// <summary>DRAFT | PENDING | PUBLISHED | HIDDEN</summary>
        public string Status { get; set; } = "";
        /// <summary>Hẹn giờ đăng (UTC). Để trống = đăng ngay.</summary>
        public DateTime? PublishAt { get; set; }
    }

    public class PostCategoryCountDto
    {
        public string Category { get; set; } = "";
        public int Count { get; set; }
    }
}
