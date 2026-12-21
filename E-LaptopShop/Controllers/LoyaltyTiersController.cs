using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Helpers;
using E_LaptopShop.Infra;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;
using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Controllers
{
    /// <summary>
    /// API quản lý LoyaltyTiers — admin tự chỉnh số tiền target & % giảm giá theo tier.
    /// Public GET để FE hiển thị bảng tier cho user (mã hoá tham khảo, không có info nhạy cảm).
    /// </summary>
    public class LoyaltyTiersController : ApiV1ControllerBase
    {
        private readonly ApplicationDbContext _db;

        public LoyaltyTiersController(ApplicationDbContext db)
        {
            _db = db;
        }

        /// <summary>🔓 [PUBLIC] Danh sách tier (active first, theo MinSpend asc).</summary>
        [HttpGet]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<IEnumerable<LoyaltyTierDto>>>> GetAll(CancellationToken ct)
        {
            var list = await _db.LoyaltyTiers
                .OrderBy(t => t.MinSpend)
                .AsNoTracking()
                .ToListAsync(ct);
            return Ok(ApiResponse<IEnumerable<LoyaltyTierDto>>.SuccessResponse(list.Select(Map)));
        }

        /// <summary>👑 [ADMIN] Cập nhật 1 tier (partial — chỉ field gửi lên).</summary>
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.LoyaltyManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<LoyaltyTierDto>>> Update(
            int id, [FromBody] UpdateLoyaltyTierDto dto, CancellationToken ct)
        {
            var tier = await _db.LoyaltyTiers.FirstOrDefaultAsync(t => t.Id == id, ct);
            if (tier == null)
                return NotFound(ApiResponse<LoyaltyTierDto>.ErrorResponse($"Tier {id} không tồn tại"));

            if (!string.IsNullOrWhiteSpace(dto.Name))           tier.Name             = dto.Name.Trim();
            if (dto.MinSpend.HasValue && dto.MinSpend >= 0)     tier.MinSpend         = dto.MinSpend.Value;
            if (dto.DiscountPercent.HasValue
                && dto.DiscountPercent >= 0
                && dto.DiscountPercent <= 100)                  tier.DiscountPercent  = dto.DiscountPercent.Value;
            if (dto.PointsMultiplier.HasValue
                && dto.PointsMultiplier > 0)                    tier.PointsMultiplier = dto.PointsMultiplier.Value;
            if (dto.IsActive.HasValue)                          tier.IsActive         = dto.IsActive.Value;

            await _db.SaveChangesAsync(ct);
            return Ok(ApiResponse<LoyaltyTierDto>.SuccessResponse(Map(tier), "Đã cập nhật"));
        }

        /// <summary>👑 [ADMIN] Tạo tier mới (vd thêm Kim Cương).</summary>
        [HttpPost]
        [HasPermission(Permissions.LoyaltyManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<LoyaltyTierDto>>> Create(
            [FromBody] LoyaltyTierDto dto, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(ApiResponse<LoyaltyTierDto>.ErrorResponse("Name bắt buộc"));

            var entity = new LoyaltyTier
            {
                Name             = dto.Name.Trim(),
                MinSpend         = dto.MinSpend,
                DiscountPercent  = dto.DiscountPercent,
                PointsMultiplier = dto.PointsMultiplier <= 0 ? 1m : dto.PointsMultiplier,
                IsActive         = dto.IsActive,
            };
            _db.LoyaltyTiers.Add(entity);
            await _db.SaveChangesAsync(ct);
            return Ok(ApiResponse<LoyaltyTierDto>.SuccessResponse(Map(entity), "Đã tạo tier"));
        }

        private static LoyaltyTierDto Map(LoyaltyTier t) => new()
        {
            Id               = t.Id,
            Name             = t.Name,
            MinSpend         = t.MinSpend,
            DiscountPercent  = t.DiscountPercent,
            PointsMultiplier = t.PointsMultiplier,
            IsActive         = t.IsActive,
        };
    }
}
