using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace E_LaptopShop.Application.DTOs
{
    public class NotificationDto
    {
        public long Id { get; set; }
        public string Title { get; set; } = null!;
        public string? Body { get; set; }
        public string Type { get; set; } = null!;
        public string? Url { get; set; }
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class NotificationListDto
    {
        public List<NotificationDto> Items { get; set; } = new();
        public int Total { get; set; }
        public int Unread { get; set; }
    }

    /// <summary>Admin gửi thông báo. UserId = null → gửi tất cả users.</summary>
    public class SendNotificationRequestDto
    {
        public int? UserId { get; set; }

        [Required(ErrorMessage = "Tiêu đề là bắt buộc.")]
        [StringLength(150, ErrorMessage = "Tiêu đề tối đa 150 ký tự.")]
        public string Title { get; set; } = null!;

        [StringLength(1000, ErrorMessage = "Nội dung tối đa 1000 ký tự.")]
        public string? Body { get; set; }

        [StringLength(50)]
        public string? Type { get; set; }

        [StringLength(255)]
        public string? Url { get; set; }
    }
}
