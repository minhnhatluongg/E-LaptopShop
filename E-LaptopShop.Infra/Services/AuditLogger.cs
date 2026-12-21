using System.Security.Claims;
using System.Text.Json;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Services
{
    /// <summary>
    /// Ghi nhật ký thao tác quản trị vào bảng AuditLogs (đổi quyền, gán vai trò, điều chỉnh kho, nhận hàng, duyệt kiểm kho, đăng bài...).
    /// Add() chỉ thêm vào DbContext; bản ghi được lưu cùng SaveChanges của thao tác chính nên không có log "ma" khi thao tác lỗi.
    /// </summary>
    public class AuditLogger : IAuditLogger
    {
        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _http;

        public AuditLogger(ApplicationDbContext db, IHttpContextAccessor http)
        {
            _db = db;
            _http = http;
        }

        public void Add(string entityName, string? entityId, string action, object? oldValues = null, object? newValues = null, int? userId = null)
        {
            var ctx = _http.HttpContext;
            if (userId == null && int.TryParse(ctx?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
                userId = uid;

            var ua = ctx?.Request.Headers["User-Agent"].ToString();
            _db.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                EntityName = Truncate(entityName, 100)!,
                EntityId = Truncate(entityId, 50),
                Action = Truncate(action, 20)!,
                OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues, Json),
                NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues, Json),
                IpAddress = Truncate(ctx?.Connection.RemoteIpAddress?.ToString(), 45),
                UserAgent = Truncate(string.IsNullOrEmpty(ua) ? null : ua, 255),
                CreatedAt = DateTime.UtcNow
            });
        }

        public async Task LogAsync(string entityName, string? entityId, string action, object? oldValues = null, object? newValues = null, CancellationToken ct = default)
        {
            Add(entityName, entityId, action, oldValues, newValues);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<PagedResult<AuditLogDto>> SearchAsync(
            string? entityName, int? userId, string? search, DateTime? from, DateTime? to,
            int page, int pageSize, CancellationToken ct = default)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize is < 1 or > 200 ? 30 : pageSize;

            var q = _db.AuditLogs.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(entityName)) q = q.Where(a => a.EntityName == entityName);
            if (userId.HasValue) q = q.Where(a => a.UserId == userId);
            if (from.HasValue)
            {
                var start = VnTime.DayStartUtc(from.Value);
                q = q.Where(a => a.CreatedAt >= start);
            }
            if (to.HasValue)
            {
                var end = VnTime.NextDayStartUtc(to.Value);
                q = q.Where(a => a.CreatedAt < end);
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                q = q.Where(a => (a.EntityId != null && a.EntityId.Contains(s))
                              || (a.NewValues != null && a.NewValues.Contains(s))
                              || (a.User != null && (a.User.Email.Contains(s) || (a.User.FirstName + " " + a.User.LastName).Contains(s))));
            }

            var total = await q.CountAsync(ct);
            var items = await q.OrderByDescending(a => a.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(a => new AuditLogDto
                {
                    Id = a.Id,
                    UserId = a.UserId,
                    UserName = a.User != null ? (a.User.FirstName + " " + a.User.LastName).Trim() : null,
                    UserEmail = a.User != null ? a.User.Email : null,
                    EntityName = a.EntityName,
                    EntityId = a.EntityId,
                    Action = a.Action,
                    OldValues = a.OldValues,
                    NewValues = a.NewValues,
                    IpAddress = a.IpAddress,
                    CreatedAt = a.CreatedAt
                })
                .ToListAsync(ct);

            return new PagedResult<AuditLogDto>(items, page, pageSize, total);
        }

        private static string? Truncate(string? s, int max) =>
            s == null ? null : (s.Length <= max ? s : s[..max]);
    }
}
