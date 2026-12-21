using System.Security.Claims;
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
    [Route("api/v1/wallet")]
    public class WalletController : ApiV1ControllerBase
    {
        private readonly IWalletService _walletService;
        private readonly ILogger<WalletController> _logger;

        public WalletController(IWalletService walletService, ILogger<WalletController> logger)
        {
            _walletService = walletService;
            _logger = logger;
        }

        private int GetUserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        // ── Customer ─────────────────────────────────────────────────────────

        /// <summary>
        /// 👤 [CUSTOMER] Xem số dư ví của bản thân.
        /// Ví tự tạo nếu chưa tồn tại.
        /// </summary>
        [HttpGet("me")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<WalletDto>>> GetMyWallet(CancellationToken ct)
        {
            try
            {
                var dto = await _walletService.GetMyWalletAsync(GetUserId(), ct);
                return Ok(ApiResponse<WalletDto>.SuccessResponse(dto));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting wallet");
                return BadRequest(ApiResponse<WalletDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// 👤 [CUSTOMER] Xem lịch sử giao dịch ví.
        /// </summary>
        [HttpGet("me/transactions")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<IEnumerable<WalletTransactionDto>>>> GetMyTransactions(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken ct = default)
        {
            try
            {
                var txs = await _walletService.GetMyTransactionsAsync(GetUserId(), pageNumber, pageSize, ct);
                return Ok(ApiResponse<IEnumerable<WalletTransactionDto>>.SuccessResponse(txs));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting transactions");
                return BadRequest(ApiResponse<IEnumerable<WalletTransactionDto>>.ErrorResponse(ex.Message));
            }
        }

        // ── Admin ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 👑 [ADMIN] Xem ví của bất kỳ user nào.
        /// </summary>
        [HttpGet("user/{userId:int}")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<WalletDto>>> GetUserWallet(int userId, CancellationToken ct)
        {
            try
            {
                var dto = await _walletService.GetWalletByUserIdAsync(userId, ct);
                return Ok(ApiResponse<WalletDto>.SuccessResponse(dto));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting wallet for user {UserId}", userId);
                return BadRequest(ApiResponse<WalletDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// 👑 [ADMIN] Nạp tiền vào ví user.
        /// </summary>
        [HttpPost("topup")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<WalletTransactionDto>>> TopUp(
            [FromBody] TopUpWalletDto dto, CancellationToken ct)
        {
            try
            {
                var tx = await _walletService.TopUpAsync(GetUserId(), dto, ct);
                return Ok(ApiResponse<WalletTransactionDto>.SuccessResponse(tx, "Nạp tiền thành công"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error topping up wallet");
                return BadRequest(ApiResponse<WalletTransactionDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// 👑 [ADMIN] Điều chỉnh số dư ví (dương = cộng, âm = trừ).
        /// </summary>
        [HttpPost("adjust")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<WalletTransactionDto>>> Adjust(
            [FromBody] AdjustWalletDto dto, CancellationToken ct)
        {
            try
            {
                var tx = await _walletService.AdjustAsync(GetUserId(), dto, ct);
                return Ok(ApiResponse<WalletTransactionDto>.SuccessResponse(tx, "Điều chỉnh thành công"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adjusting wallet");
                return BadRequest(ApiResponse<WalletTransactionDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// 👑 [ADMIN] Khoá / mở khoá ví user.
        /// </summary>
        [HttpPut("user/{userId:int}/lock")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<WalletDto>>> SetLock(
            int userId, [FromBody] LockWalletDto dto, CancellationToken ct)
        {
            try
            {
                var wallet = await _walletService.SetLockAsync(userId, dto.IsLocked, dto.Reason, ct);
                var msg = dto.IsLocked ? "Ví đã bị khoá" : "Ví đã được mở khoá";
                return Ok(ApiResponse<WalletDto>.SuccessResponse(wallet, msg));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error setting wallet lock for user {UserId}", userId);
                return BadRequest(ApiResponse<WalletDto>.ErrorResponse(ex.Message));
            }
        }

        // ────────────────────── Redeem Codes ──────────────────────

        /// <summary>👑 [ADMIN] Generate N mã quà tặng (mệnh giá cố định).</summary>
        [HttpPost("codes/generate")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<IEnumerable<WalletRedeemCodeDto>>>> GenerateCodes(
            [FromBody] GenerateRedeemCodeDto dto, CancellationToken ct)
        {
            try
            {
                var codes = await _walletService.GenerateRedeemCodesAsync(GetUserId(), dto, ct);
                return Ok(ApiResponse<IEnumerable<WalletRedeemCodeDto>>.SuccessResponse(codes, $"Đã tạo {dto.Count} mã"));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<IEnumerable<WalletRedeemCodeDto>>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>👑 [ADMIN] Danh sách mã với filter (mới nhất trước).</summary>
        [HttpGet("codes")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<IEnumerable<WalletRedeemCodeDto>>>> ListCodes(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 100,
            [FromQuery] string? status = null,
            [FromQuery] decimal? minAmount = null,
            [FromQuery] decimal? maxAmount = null,
            [FromQuery] DateTime? from = null,
            [FromQuery] DateTime? to = null,
            CancellationToken ct = default)
        {
            var list = await _walletService.ListRedeemCodesAsync(
                pageNumber, pageSize, status, minAmount, maxAmount, from, to, ct);
            return Ok(ApiResponse<IEnumerable<WalletRedeemCodeDto>>.SuccessResponse(list));
        }

        /// <summary>👑 [ADMIN] Xoá mã chưa sử dụng (single).</summary>
        [HttpDelete("codes/{id:int}")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<object>>> DeleteCode(int id, CancellationToken ct = default)
        {
            try
            {
                await _walletService.DeleteRedeemCodeAsync(id, ct);
                return Ok(ApiResponse<object>.SuccessResponse(new { }, "Đã xoá mã"));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<object>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>👑 [ADMIN] Xoá hàng loạt mã chưa sử dụng.</summary>
        [HttpDelete("codes/bulk")]
        [HasPermission(Permissions.WalletManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<object>>> BulkDeleteCodes(
            [FromBody] BulkDeleteCodesRequest request, CancellationToken ct = default)
        {
            var deleted = await _walletService.BulkDeleteRedeemCodesAsync(request.Ids, ct);
            return Ok(ApiResponse<object>.SuccessResponse(new { deleted }, $"Đã xoá {deleted} mã"));
        }

        /// <summary>👤 [CUSTOMER] Nhập code để cộng tiền vào ví.</summary>
        [HttpPost("codes/redeem")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<WalletTransactionDto>>> RedeemCode(
            [FromBody] RedeemCodeRequestDto dto, CancellationToken ct)
        {
            try
            {
                var tx = await _walletService.RedeemCodeAsync(GetUserId(), dto.Code, ct);
                return Ok(ApiResponse<WalletTransactionDto>.SuccessResponse(tx, "Nạp ví thành công"));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<WalletTransactionDto>.ErrorResponse(ex.Message));
            }
        }
    }

    public class BulkDeleteCodesRequest
    {
        public List<int> Ids { get; set; } = new();
    }
}
