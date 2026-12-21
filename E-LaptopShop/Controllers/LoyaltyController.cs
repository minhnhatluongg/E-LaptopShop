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

namespace E_LaptopShop.Controllers
{
    [Route("api/v1/loyalty")]
    public class LoyaltyController : ApiV1ControllerBase
    {
        private readonly ILoyaltyService _loyaltyService;

        public LoyaltyController(ILoyaltyService loyaltyService)
        {
            _loyaltyService = loyaltyService;
        }

        private int GetUserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        /// <summary>👤 [CUSTOMER] Hạng thành viên hiện tại của tôi (để hiển thị ví theo hạng).</summary>
        [HttpGet("me")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<MyLoyaltyDto>>> GetMine(CancellationToken ct)
        {
            var data = await _loyaltyService.GetMyLoyaltyAsync(GetUserId(), ct);
            return Ok(ApiResponse<MyLoyaltyDto>.SuccessResponse(data));
        }
    }
}
