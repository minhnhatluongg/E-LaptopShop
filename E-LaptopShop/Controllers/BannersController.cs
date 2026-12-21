using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.Banners.Commands.CreateBanner;
using E_LaptopShop.Application.Features.Banners.Commands.DeleteBanner;
using E_LaptopShop.Application.Features.Banners.Commands.SetBannerOrder;
using E_LaptopShop.Application.Features.Banners.Commands.UpdateBanner;
using E_LaptopShop.Application.Features.Banners.Queries.GetActiveBanners;
using E_LaptopShop.Application.Features.Banners.Queries.GetAllBanners;
using E_LaptopShop.Application.Features.Banners.Queries.GetBannerById;
using E_LaptopShop.Application.Features.Banners.Queries.SuggestBannerText;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    [Route("api/v1/banners")]
    public class BannersController : ApiV1ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ILogger<BannersController> _logger;

        public BannersController(IMediator mediator, ILogger<BannersController> logger)
        {
            _mediator = mediator;
            _logger   = logger;
        }

        // ── AI ────────────────────────────────────────────────────────────────

        /// <summary>👑 [ADMIN] AI gợi ý tiêu đề/subtitle từ ảnh banner.</summary>
        [HttpPost("ai-suggest")]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<AiBannerSuggestion>>> AiSuggest(
            [FromBody] SuggestBannerRequest body, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(body?.ImageUrl))
                return BadRequest(ApiResponse<AiBannerSuggestion>.ErrorResponse("ImageUrl bắt buộc"));

            var result = await _mediator.Send(new SuggestBannerTextQuery { ImageUrl = body.ImageUrl }, ct);
            return Ok(ApiResponse<AiBannerSuggestion>.SuccessResponse(result));
        }

        // ── Public ────────────────────────────────────────────────────────────

        /// <summary>🔓 [PUBLIC] Banner active theo vị trí (carousel homepage).</summary>
        [HttpGet("active")]
        [AllowAnonymous]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<IEnumerable<BannerDto>>>> GetActive(
            [FromQuery] string position = "HOMEPAGE_TOP", CancellationToken ct = default)
        {
            var result = await _mediator.Send(new GetActiveBannersQuery { Position = position }, ct);
            return Ok(ApiResponse<IEnumerable<BannerDto>>.SuccessResponse(result));
        }

        // ── Admin ─────────────────────────────────────────────────────────────

        /// <summary>👑 [ADMIN] Toàn bộ banner (kể cả inactive).</summary>
        [HttpGet]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<IEnumerable<BannerDto>>>> GetAll(CancellationToken ct)
        {
            var result = await _mediator.Send(new GetAllBannersQuery(), ct);
            return Ok(ApiResponse<IEnumerable<BannerDto>>.SuccessResponse(result));
        }

        /// <summary>👑 [ADMIN] Chi tiết một banner.</summary>
        [HttpGet("{id:int}")]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<BannerDto>>> GetById(int id, CancellationToken ct)
        {
            var result = await _mediator.Send(new GetBannerByIdQuery { Id = id }, ct);
            if (result is null) return NotFound(ApiResponse<BannerDto>.ErrorResponse("Banner not found"));
            return Ok(ApiResponse<BannerDto>.SuccessResponse(result));
        }

        /// <summary>👑 [ADMIN] Tạo banner mới.</summary>
        [HttpPost]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<BannerDto>>> Create(
            [FromBody] CreateBannerDto dto, CancellationToken ct)
        {
            try
            {
                var result = await _mediator.Send(new CreateBannerCommand
                {
                    Title        = dto.Title,
                    Subtitle     = dto.Subtitle,
                    ImageUrl     = dto.ImageUrl,
                    LinkUrl      = dto.LinkUrl,
                    Position     = dto.Position ?? "HOMEPAGE_TOP",
                    DisplayOrder = dto.DisplayOrder,
                    StartsAt     = dto.StartsAt,
                    EndsAt       = dto.EndsAt,
                    IsActive     = dto.IsActive,
                    StyleConfig  = dto.StyleConfig,
                }, ct);
                return CreatedAtAction(nameof(GetById), new { id = result.Id },
                    ApiResponse<BannerDto>.SuccessResponse(result, "Tạo banner thành công"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating banner");
                return BadRequest(ApiResponse<BannerDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>👑 [ADMIN] Cập nhật banner.</summary>
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<BannerDto>>> Update(
            int id, [FromBody] UpdateBannerDto dto, CancellationToken ct)
        {
            var result = await _mediator.Send(new UpdateBannerCommand
            {
                Id           = id,
                Title        = dto.Title,
                Subtitle     = dto.Subtitle,
                ImageUrl     = dto.ImageUrl,
                LinkUrl      = dto.LinkUrl,
                Position     = dto.Position,
                DisplayOrder = dto.DisplayOrder,
                StartsAt     = dto.StartsAt,
                EndsAt       = dto.EndsAt,
                IsActive     = dto.IsActive,
                StyleConfig  = dto.StyleConfig,
            }, ct);

            if (result is null) return NotFound(ApiResponse<BannerDto>.ErrorResponse("Banner not found"));
            return Ok(ApiResponse<BannerDto>.SuccessResponse(result));
        }

        /// <summary>👑 [ADMIN] Xoá banner.</summary>
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<int>>> Delete(int id, CancellationToken ct)
        {
            var ok = await _mediator.Send(new DeleteBannerCommand { Id = id }, ct);
            return Ok(new ApiResponse<int>
            {
                Success = ok,
                Data    = id,
                Message = ok ? "Deleted" : "Banner not found",
            });
        }

        /// <summary>👑 [ADMIN] Đổi thứ tự nhanh.</summary>
        [HttpPut("{id:int}/order")]
        [HasPermission(Permissions.BannersManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<BannerDto>>> SetOrder(
            int id, [FromQuery] int order, CancellationToken ct)
        {
            var result = await _mediator.Send(new SetBannerOrderCommand { Id = id, Order = order }, ct);
            if (result is null) return NotFound(ApiResponse<BannerDto>.ErrorResponse("Banner not found"));
            return Ok(ApiResponse<BannerDto>.SuccessResponse(result));
        }
    }

    public record SuggestBannerRequest(string ImageUrl);
}
