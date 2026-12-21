using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.ProductImage.Commands.CreateProductImage;
using E_LaptopShop.Application.Features.ProductImage.Commands.CreateProductImageWithSysFile;
using E_LaptopShop.Application.Features.ProductImage.Commands.DeleteProductImgages;
using E_LaptopShop.Application.Features.ProductImage.Commands.SetMainImage;
using E_LaptopShop.Application.Features.ProductImage.Commands.UpdateProductImage;
using E_LaptopShop.Application.Features.ProductImage.Queries.GetAllProductImage;
using E_LaptopShop.Application.Features.ProductImage.Queries.GetImagesByProductId;
using E_LaptopShop.Application.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

using E_LaptopShop.Helpers;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    public class ProductImageController : ApiV1ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ILogger<ProductImageController> _logger;

        public ProductImageController(IMediator mediator, ILogger<ProductImageController> logger)
        {
            _mediator = mediator;
            _logger = logger;
        }

        /// <summary>
        /// 👑 [ADMIN] Lấy tất cả ảnh sản phẩm với phân trang
        /// </summary>
        [HttpGet("GetAllProductImage")]
        [HasPermission(Permissions.ProductsView)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PagedResult<ProductImageDto>>>> GetAllProductImageAndPagination(
            [FromQuery] GetAllProductImageQuery query)
        {
            try
            {
                var result = await _mediator.Send(query);
                return Ok(ApiResponse<PagedResult<ProductImageDto>>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while getting paginated product images");
                return StatusCode(500, ApiResponse<PagedResult<ProductImageDto>>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// 🔓 [PUBLIC] Lấy ảnh theo ProductId - Dành cho catalog
        /// </summary>
        [HttpGet("GetByProductId")]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<IEnumerable<ProductImageDto>>>> GetByProductId(int productId)
        {
            try
            {
                var query = new GetImagesByProductIdQuery { ProductId = productId };
                var result = await _mediator.Send(query);
                return Ok(ApiResponse<IEnumerable<ProductImageDto>>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while getting images for product {productId}");
                return StatusCode(500, ApiResponse<IEnumerable<ProductImageDto>>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        [HttpPost("CreateProductImage")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductImageDto>>> Create([FromBody] CreateProductImageCommand command)
        {
            try
            {
                var result = await _mediator.Send(command);
                return CreatedAtAction(
                    nameof(GetByProductId),
                    new { productId = result.ProductId },
                    ApiResponse<ProductImageDto>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while creating product image");
                return StatusCode(500, ApiResponse<ProductImageDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        [HttpPut("Update")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductImageDto>>> Update(int id, [FromBody] UpdateProductImageCommand command)
        {
            try
            {
                if (id != command.Id)
                    return BadRequest(ApiResponse<ProductImageDto>.ErrorResponse("ID mismatch"));

                var result = await _mediator.Send(command);
                return Ok(ApiResponse<ProductImageDto>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while updating product image {id}");
                return StatusCode(500, ApiResponse<ProductImageDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        [HttpDelete("Delete")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<int>>> Delete(int id)
        {
            try
            {
                var command = new DeleteProductImageCommand(id);
                var result = await _mediator.Send(command);
                return Ok(ApiResponse<int>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while deleting product image {id}");
                return StatusCode(500, ApiResponse<int>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        [HttpPut("SetMainImage")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductImageDto>>> SetMainImage(int id)
        {
            try
            {
                var command = new SetMainImageCommand(id);
                var result = await _mediator.Send(command);
                return Ok(ApiResponse<ProductImageDto>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while setting main image {id}");
                return StatusCode(500, ApiResponse<ProductImageDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        [HttpPost("product/{productId}/images")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductImageDto>>> CreateProductImage(
                int productId,
                [FromBody] CreateProductImageWithSysFileCommand command)
        {
            try
            {
                if (productId != command.ProductId)
                    return BadRequest(ApiResponse<ProductImageDto>.ErrorResponse("Product ID mismatch"));

                command.CreatedBy = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";

                var result = await _mediator.Send(command);
                return CreatedAtAction(
                    nameof(GetByProductId),
                    new { productId = result.ProductId },
                    ApiResponse<ProductImageDto>.SuccessResponse(result, "Product image created successfully"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while creating product image with SysFile");
                return StatusCode(500, ApiResponse<ProductImageDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }
    }
}
