using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.ProductGifts.Commands.AddProductGift;
using E_LaptopShop.Application.Features.ProductGifts.Commands.BulkAddGifts;
using E_LaptopShop.Application.Features.ProductGifts.Commands.DeleteProductGift;
using E_LaptopShop.Application.Features.ProductGifts.Queries.GetGiftsByProduct;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;
using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Controllers
{
    /// <summary>
    /// Controller — chỉ điều phối:
    /// Controller → MediatR (CQRS) → Service → Repository.
    /// </summary>
    public class ProductGiftsController : ApiV1ControllerBase
    {
        private readonly IMediator _mediator;

        public ProductGiftsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>🔓 [PUBLIC] Danh sách gift của 1 product (active only).</summary>
        [HttpGet("by-product/{productId:int}")]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<IEnumerable<ProductGiftDto>>>> GetByProduct(
            int productId, CancellationToken ct)
        {
            var list = await _mediator.Send(new GetGiftsByProductQuery { ProductId = productId }, ct);
            return Ok(ApiResponse<IEnumerable<ProductGiftDto>>.SuccessResponse(list));
        }

        /// <summary>👑 [ADMIN] Thêm gift cho 1 product.</summary>
        [HttpPost]
        [HasPermission(Permissions.ProductsManage, Permissions.GiftsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductGiftDto>>> Add(
            [FromBody] AddProductGiftCommand command, CancellationToken ct)
        {
            try
            {
                var createdBy = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var result = await _mediator.Send(command with { CreatedBy = createdBy }, ct);
                return Ok(ApiResponse<ProductGiftDto>.SuccessResponse(result, "Đã thêm quà tặng"));
            }
            catch (System.InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<ProductGiftDto>.ErrorResponse(ex.Message));
            }
            catch (System.ArgumentException ex)
            {
                return BadRequest(ApiResponse<ProductGiftDto>.ErrorResponse(ex.Message));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<ProductGiftDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>👑 [ADMIN] Xóa gift khỏi product.</summary>
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.ProductsManage, Permissions.GiftsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<int>>> Delete(int id, CancellationToken ct)
        {
            var deleted = await _mediator.Send(new DeleteProductGiftCommand { Id = id }, ct);
            if (deleted == 0)
                return NotFound(ApiResponse<int>.ErrorResponse("Không tìm thấy"));
            return Ok(ApiResponse<int>.SuccessResponse(deleted, "Đã xóa quà tặng"));
        }

        /// <summary>
        /// 👑 [ADMIN] Bulk add: gán N quà tặng cho M sản phẩm chính.
        /// Idempotent — bỏ qua các cặp đã tồn tại.
        /// </summary>
        [HttpPost("bulk")]
        [HasPermission(Permissions.ProductsManage, Permissions.GiftsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<BulkAddGiftsResult>>> BulkAdd(
            [FromBody] BulkAddGiftsCommand command, CancellationToken ct)
        {
            var createdBy = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _mediator.Send(command with { CreatedBy = createdBy }, ct);
            return Ok(ApiResponse<BulkAddGiftsResult>.SuccessResponse(
                result,
                $"Đã tạo {result.Created} · Bỏ qua {result.Skipped}"));
        }
    }
}
