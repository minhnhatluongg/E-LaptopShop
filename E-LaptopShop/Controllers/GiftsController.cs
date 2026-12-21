using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.Gifts.Commands.AddProductGift;
using E_LaptopShop.Application.Features.Gifts.Commands.CreateGift;
using E_LaptopShop.Application.Features.Gifts.Commands.DeleteGift;
using E_LaptopShop.Application.Features.Gifts.Commands.RemoveProductGift;
using E_LaptopShop.Application.Features.Gifts.Commands.UpdateGift;
using E_LaptopShop.Application.Features.Gifts.Queries.GetAllGifts;
using E_LaptopShop.Application.Features.Gifts.Queries.GetGiftById;
using E_LaptopShop.Application.Features.Gifts.Queries.GetGiftStats;
using E_LaptopShop.Application.Features.Gifts.Queries.GetProductGifts;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    [Route("api/v1/gifts")]
    public class GiftsController : ApiV1ControllerBase
    {
        private readonly IMediator               _mediator;
        private readonly ILogger<GiftsController> _logger;

        public GiftsController(IMediator mediator, ILogger<GiftsController> logger)
        {
            _mediator = mediator;
            _logger   = logger;
        }

        private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system";

        // ── Catalog ───────────────────────────────────────────────────────────

        /// <summary>[ADMIN] Danh sách quà tặng catalog</summary>
        [HttpGet]
        [HasPermission(Permissions.GiftsManage)]
        public async Task<ActionResult<ApiResponse<IEnumerable<GiftDto>>>> GetAll(
            [FromQuery] bool activeOnly = false, CancellationToken ct = default)
        {
            var result = await _mediator.Send(new GetAllGiftsQuery { ActiveOnly = activeOnly }, ct);
            return Ok(ApiResponse<IEnumerable<GiftDto>>.SuccessResponse(result));
        }

        /// <summary>[PUBLIC] Lấy quà theo ID</summary>
        [HttpGet("{id:int}")]
        [AllowAnonymous]
        public async Task<ActionResult<ApiResponse<GiftDto>>> GetById(int id, CancellationToken ct = default)
        {
            var result = await _mediator.Send(new GetGiftByIdQuery { Id = id }, ct);
            if (result is null) return NotFound(ApiResponse<GiftDto>.ErrorResponse("Quà tặng không tồn tại"));
            return Ok(ApiResponse<GiftDto>.SuccessResponse(result));
        }

        /// <summary>[ADMIN] Tạo quà tặng mới</summary>
        [HttpPost]
        [HasPermission(Permissions.GiftsManage)]
        public async Task<ActionResult<ApiResponse<GiftDto>>> Create([FromBody] UpsertGiftDto dto, CancellationToken ct = default)
        {
            try
            {
                var result = await _mediator.Send(new CreateGiftCommand
                {
                    Name         = dto.Name,
                    Description  = dto.Description,
                    ThumbnailUrl = dto.ThumbnailUrl,
                    Stock        = dto.Stock,
                    IsActive     = dto.IsActive,
                    CreatedBy    = ActorId,
                }, ct);
                return Ok(ApiResponse<GiftDto>.SuccessResponse(result, "Tạo quà tặng thành công"));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ApiResponse<GiftDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating gift");
                return BadRequest(ApiResponse<GiftDto>.ErrorResponse("Tạo thất bại"));
            }
        }

        /// <summary>[ADMIN] Cập nhật quà tặng</summary>
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.GiftsManage)]
        public async Task<ActionResult<ApiResponse<GiftDto>>> Update(int id, [FromBody] UpsertGiftDto dto, CancellationToken ct = default)
        {
            try
            {
                var result = await _mediator.Send(new UpdateGiftCommand
                {
                    Id           = id,
                    Name         = dto.Name,
                    Description  = dto.Description,
                    ThumbnailUrl = dto.ThumbnailUrl,
                    Stock        = dto.Stock,
                    IsActive     = dto.IsActive,
                }, ct);
                return Ok(ApiResponse<GiftDto>.SuccessResponse(result));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ApiResponse<GiftDto>.ErrorResponse(ex.Message));
            }
            catch (KeyNotFoundException)
            {
                return NotFound(ApiResponse<GiftDto>.ErrorResponse("Không tìm thấy quà tặng"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating gift {Id}", id);
                return BadRequest(ApiResponse<GiftDto>.ErrorResponse("Cập nhật thất bại"));
            }
        }

        /// <summary>[ADMIN] Xoá quà tặng</summary>
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.GiftsManage)]
        public async Task<ActionResult<ApiResponse<object>>> Delete(int id, CancellationToken ct = default)
        {
            await _mediator.Send(new DeleteGiftCommand { Id = id }, ct);
            return Ok(ApiResponse<object>.SuccessResponse(new { }, "Đã xoá"));
        }

        // ── ProductGifts ──────────────────────────────────────────────────────

        /// <summary>[PUBLIC] Lấy danh sách quà tặng của 1 sản phẩm</summary>
        [HttpGet("by-product/{productId:int}")]
        [AllowAnonymous]
        public async Task<ActionResult<ApiResponse<IEnumerable<ProductGiftItemDto>>>> GetByProduct(
            int productId, CancellationToken ct = default)
        {
            var result = await _mediator.Send(new GetProductGiftsQuery { ProductId = productId }, ct);
            return Ok(ApiResponse<IEnumerable<ProductGiftItemDto>>.SuccessResponse(result));
        }

        /// <summary>[ADMIN] Gán quà tặng cho sản phẩm</summary>
        [HttpPost("by-product/{productId:int}")]
        [HasPermission(Permissions.GiftsManage, Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<object>>> AddToProduct(
            int productId, [FromBody] AddProductGiftRequest req, CancellationToken ct = default)
        {
            await _mediator.Send(new AddProductGiftCommand
            {
                ProductId = productId,
                GiftId    = req.GiftId,
                Quantity  = req.Quantity,
                GiftPrice = req.GiftPrice,
                Note      = req.Note,
            }, ct);
            return Ok(ApiResponse<object>.SuccessResponse(new { }, "Đã thêm quà tặng"));
        }

        /// <summary>[ADMIN] Xoá quà tặng khỏi sản phẩm</summary>
        [HttpDelete("product-gift/{id:int}")]
        [HasPermission(Permissions.GiftsManage, Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<object>>> RemoveFromProduct(int id, CancellationToken ct = default)
        {
            await _mediator.Send(new RemoveProductGiftCommand { Id = id }, ct);
            return Ok(ApiResponse<object>.SuccessResponse(new { }, "Đã xoá"));
        }

        // ── Stats ─────────────────────────────────────────────────────────────

        /// <summary>[ADMIN] Thống kê quà tặng theo tháng / quý</summary>
        [HttpGet("stats")]
        [HasPermission(Permissions.GiftsManage)]
        public async Task<ActionResult<ApiResponse<GiftStatsDto>>> GetStats(
            [FromQuery] int year = 0, CancellationToken ct = default)
        {
            if (year == 0) year = DateTime.UtcNow.Year;
            var result = await _mediator.Send(new GetGiftStatsQuery { Year = year }, ct);
            return Ok(ApiResponse<GiftStatsDto>.SuccessResponse(result));
        }
    }

    // ── Request DTO ───────────────────────────────────────────────────────────
    public class AddProductGiftRequest
    {
        public int     GiftId    { get; set; }
        public int     Quantity  { get; set; } = 1;
        public decimal GiftPrice { get; set; } = 0;
        public string? Note      { get; set; }
    }
}
