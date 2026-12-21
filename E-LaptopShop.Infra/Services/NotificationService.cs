using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services
{
    /// <summary>
    /// Notification service — truy cập trực tiếp DbContext (đặt ở Infra như LoyaltyService).
    /// Broadcast ("gửi tất cả") được lưu thành 1 bản ghi/user để theo dõi đã đọc riêng cho từng người.
    /// </summary>
    public class NotificationService : INotificationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(ApplicationDbContext db, ILogger<NotificationService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<NotificationListDto> GetMyAsync(int userId, int page, int pageSize, bool unreadOnly, CancellationToken ct = default)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

            var baseQuery = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);

            var total  = await baseQuery.CountAsync(ct);
            var unread = await baseQuery.CountAsync(n => !n.IsRead, ct);

            var query = unreadOnly ? baseQuery.Where(n => !n.IsRead) : baseQuery;
            var items = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(n => new NotificationDto
                {
                    Id = n.Id,
                    Title = n.Title,
                    Body = n.Body,
                    Type = n.Type,
                    Url = n.Url,
                    IsRead = n.IsRead,
                    ReadAt = n.ReadAt,
                    CreatedAt = n.CreatedAt,
                })
                .ToListAsync(ct);

            return new NotificationListDto { Items = items, Total = total, Unread = unread };
        }

        public Task<int> GetUnreadCountAsync(int userId, CancellationToken ct = default) =>
            _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

        public async Task MarkReadAsync(int userId, long id, CancellationToken ct = default)
        {
            var notif = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct);
            if (notif == null || notif.IsRead) return;
            notif.IsRead = true;
            notif.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        public async Task MarkAllReadAsync(int userId, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var unread = await _db.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync(ct);
            if (unread.Count == 0) return;
            foreach (var n in unread) { n.IsRead = true; n.ReadAt = now; }
            await _db.SaveChangesAsync(ct);
        }

        public async Task<int> SendToUserAsync(int userId, SendNotificationRequestDto dto, CancellationToken ct = default)
        {
            _db.Notifications.Add(BuildNotification(userId, dto));
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("[Notification] Admin sent to user {UserId}: {Title}", userId, dto.Title);
            return 1;
        }

        public async Task<int> SendToAllAsync(SendNotificationRequestDto dto, CancellationToken ct = default)
        {
            var userIds = await _db.Users.Where(u => u.IsActive).Select(u => u.Id).ToListAsync(ct);
            if (userIds.Count == 0) return 0;

            var batch = userIds.Select(uid => BuildNotification(uid, dto)).ToList();
            await _db.Notifications.AddRangeAsync(batch, ct);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("[Notification] Admin broadcast to {Count} users: {Title}", userIds.Count, dto.Title);
            return userIds.Count;
        }

        private static Notification BuildNotification(int userId, SendNotificationRequestDto dto) => new()
        {
            UserId    = userId,
            Title     = dto.Title.Trim(),
            Body      = string.IsNullOrWhiteSpace(dto.Body) ? null : dto.Body.Trim(),
            Type      = string.IsNullOrWhiteSpace(dto.Type) ? "ADMIN" : dto.Type.Trim(),
            Url       = string.IsNullOrWhiteSpace(dto.Url) ? null : dto.Url.Trim(),
            IsRead    = false,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
