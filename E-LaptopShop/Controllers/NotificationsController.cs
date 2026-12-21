using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    [Route("api/v1/notifications")]
    public class NotificationsController : ApiV1ControllerBase
    {
        private readonly INotificationService _service;

        public NotificationsController(INotificationService service)
        {
            _service = service;
        }

        private int GetUserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        /// <summary>👤 [CUSTOMER] Danh sách thông báo của tôi (mới nhất trước).</summary>
        [HttpGet]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<NotificationListDto>>> GetMine(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] bool unreadOnly = false,
            CancellationToken ct = default)
        {
            var data = await _service.GetMyAsync(GetUserId(), page, pageSize, unreadOnly, ct);
            return Ok(ApiResponse<NotificationListDto>.SuccessResponse(data));
        }

        /// <summary>👤 [CUSTOMER] Số thông báo chưa đọc (cho badge chuông).</summary>
        [HttpGet("unread-count")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<int>>> UnreadCount(CancellationToken ct)
        {
            var count = await _service.GetUnreadCountAsync(GetUserId(), ct);
            return Ok(ApiResponse<int>.SuccessResponse(count));
        }

        /// <summary>👤 [CUSTOMER] Đánh dấu 1 thông báo đã đọc.</summary>
        [HttpPut("{id:long}/read")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<object>>> MarkRead(long id, CancellationToken ct)
        {
            await _service.MarkReadAsync(GetUserId(), id, ct);
            return Ok(ApiResponse<object>.SuccessResponse(null!, "Đã đánh dấu đã đọc"));
        }

        /// <summary>👤 [CUSTOMER] Đánh dấu tất cả đã đọc.</summary>
        [HttpPut("read-all")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<object>>> MarkAllRead(CancellationToken ct)
        {
            await _service.MarkAllReadAsync(GetUserId(), ct);
            return Ok(ApiResponse<object>.SuccessResponse(null!, "Đã đánh dấu tất cả đã đọc"));
        }

        /// <summary>👑 [ADMIN] Gửi thông báo tới 1 user (UserId) hoặc tất cả (UserId = null).</summary>
        [HttpPost("send")]
        [HasPermission(Permissions.NotificationsSend)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<object>>> Send([FromBody] SendNotificationRequestDto request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Title))
                return BadRequest(ApiResponse<object>.ErrorResponse("Tiêu đề là bắt buộc."));

            int sent;
            string message;
            if (request.UserId.HasValue)
            {
                sent = await _service.SendToUserAsync(request.UserId.Value, request, ct);
                message = $"Đã gửi thông báo tới user #{request.UserId.Value}.";
            }
            else
            {
                sent = await _service.SendToAllAsync(request, ct);
                message = $"Đã gửi thông báo tới {sent} người dùng.";
            }

            return Ok(ApiResponse<object>.SuccessResponse(new { sent }, message));
        }
    }
}
