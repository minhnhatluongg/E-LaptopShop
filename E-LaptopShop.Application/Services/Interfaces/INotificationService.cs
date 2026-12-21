using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface INotificationService
    {
        /// <summary>Danh sách thông báo của user (mới nhất trước) + tổng & số chưa đọc.</summary>
        Task<NotificationListDto> GetMyAsync(int userId, int page, int pageSize, bool unreadOnly, CancellationToken ct = default);

        Task<int> GetUnreadCountAsync(int userId, CancellationToken ct = default);

        Task MarkReadAsync(int userId, long id, CancellationToken ct = default);

        Task MarkAllReadAsync(int userId, CancellationToken ct = default);

        /// <summary>Admin: gửi tới 1 user. Trả về số bản ghi đã tạo (1).</summary>
        Task<int> SendToUserAsync(int userId, SendNotificationRequestDto dto, CancellationToken ct = default);

        /// <summary>Admin: gửi tới tất cả user đang hoạt động. Trả về số user nhận được.</summary>
        Task<int> SendToAllAsync(SendNotificationRequestDto dto, CancellationToken ct = default);
    }
}
