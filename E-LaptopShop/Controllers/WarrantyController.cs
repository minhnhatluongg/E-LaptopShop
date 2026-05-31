using E_LaptopShop.Application.Common;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_LaptopShop.Controllers
{
    [ApiController]
    [Route("api/v1/warranty")]
    public class WarrantyController : ControllerBase
    {
        private readonly IWarrantyService _warrantyService;

        public WarrantyController(IWarrantyService warrantyService)
            => _warrantyService = warrantyService;

        /// <summary>
        /// Tra cứu phiếu bảo hành bằng WarrantyCode ("WR-xxxx") hoặc SerialNumber.
        /// Public — không cần đăng nhập.
        /// </summary>
        [HttpGet("lookup")]
        [AllowAnonymous]
        public async Task<IActionResult> Lookup([FromQuery] string query, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(query))
                return BadRequest(ApiResponse<object>.ErrorResponse("Vui lòng nhập mã bảo hành hoặc số serial."));

            var result = await _warrantyService.LookupAsync(query.Trim(), ct);

            if (result == null)
                return NotFound(ApiResponse<object>.ErrorResponse(
                    "Không tìm thấy phiếu bảo hành. Vui lòng kiểm tra lại mã hoặc số serial."));

            return Ok(ApiResponse<object>.SuccessResponse(result, "Tìm thấy phiếu bảo hành."));
        }

        /// <summary>
        /// Lấy tất cả phiếu bảo hành của user đang đăng nhập.
        /// </summary>
        [HttpGet("my")]
        [Authorize]
        public async Task<IActionResult> GetMine(CancellationToken ct)
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();

            var result = await _warrantyService.GetByUserIdAsync(userId, ct);
            return Ok(ApiResponse<object>.SuccessResponse(result));
        }

        /// <summary>
        /// Lấy phiếu bảo hành theo orderId (Admin hoặc user sở hữu đơn).
        /// </summary>
        [HttpGet("order/{orderId:int}")]
        [Authorize]
        public async Task<IActionResult> GetByOrder(int orderId, CancellationToken ct)
        {
            var result = await _warrantyService.GetByOrderIdAsync(orderId, ct);
            return Ok(ApiResponse<object>.SuccessResponse(result));
        }

        // ── Helper ─────────────────────────────────────────────────────────
        private int GetUserId()
        {
            var claim = User.FindFirst("sub") ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            return int.TryParse(claim?.Value, out var id) ? id : 0;
        }
    }
}
