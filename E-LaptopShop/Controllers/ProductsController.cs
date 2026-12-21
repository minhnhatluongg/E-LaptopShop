using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MediatR;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Features.Products.Commands.CreateProduct;
using E_LaptopShop.Application.Features.Products.Commands.UpdateProduct;
using E_LaptopShop.Application.Features.Products.Commands.DeleteProduct;
using E_LaptopShop.Application.Features.Products.Queries.GetProductById;
using E_LaptopShop.Application.Features.Products.Queries.GetAllProducts;
using E_LaptopShop.Application.Common.Pagination;

using E_LaptopShop.Helpers;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers;

public class PriceHistoryDto
{
    public long LogId { get; set; }
    public DateTime ChangedAt { get; set; }
    public int? ChangedBy { get; set; }
    public string? Metadata { get; set; }
}

public class ProductsController : ApiV1ControllerBase
{
    private readonly IMediator _mediator;
    private readonly E_LaptopShop.Infra.ApplicationDbContext _db;
    private readonly E_LaptopShop.Application.Services.Interfaces.ICatalogService _catalog;
    private readonly E_LaptopShop.Application.Services.Interfaces.IPermissionService _permissions;
    public string EntityName = "Product";

    public ProductsController(IMediator mediator, E_LaptopShop.Infra.ApplicationDbContext db,
        E_LaptopShop.Application.Services.Interfaces.ICatalogService catalog,
        E_LaptopShop.Application.Services.Interfaces.IPermissionService permissions)
    {
        _mediator    = mediator;
        _db          = db;
        _catalog     = catalog;
        _permissions = permissions;
    }

    /// <summary>
    /// 🔓 [PUBLIC] Lấy tất cả sản phẩm - Dành cho catalog.
    /// Đa nhóm: group (laptop|pc|ghe-gaming|chuot|ban-phim|all), includeSubcategories, onSale, finalPriceMin/Max,
    /// attr=code:k1,k2 (lặp lại). Search không phân biệt dấu. Không truyền group/categoryId: cửa hàng → laptop.
    /// Khách (không có quyền products.view) luôn chỉ thấy sản phẩm đang bán.
    /// </summary>
    [HttpGet("GetAllProducts")]
    [Tags(ApiTags.Public)]
    public async Task<ActionResult<ApiResponse<IEnumerable<ProductDto>>>> GetAll([FromQuery] GetAllProductsQuery query, CancellationToken ct)
    {
        query.CallerIsStaff = await User.CanViewHiddenProductsAsync(_permissions, ct);
        var products = await _mediator.Send(query, ct);
        return Ok(ApiResponse<PagedResult<ProductDto>>.SuccessResponse(products));
    }

    /// <summary>
    /// 🔓 [PUBLIC] Lấy chi tiết sản phẩm - Dành cho catalog
    /// </summary>
    [HttpGet("GetProductById/{id}")]
    [Tags(ApiTags.Public)]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetById(int id, CancellationToken ct)
    {
        var product = await _mediator.Send(new GetProductByIdQuery { Id = id }, ct);
        // Sản phẩm ẩn (hoặc danh mục/nhóm ẩn): khách nhận 404 như không tồn tại
        if (!await User.CanViewHiddenProductsAsync(_permissions, ct) && !await _catalog.IsPubliclyVisibleAsync(id, ct))
            throw new KeyNotFoundException($"Product with ID {id} not found");
        await _catalog.EnrichAsync(new[] { product }, withVariants: true, ct);
        return Ok(ApiResponse<ProductDto>.SuccessResponse(product));
    }

    /// <summary>
    /// 🔓 [PUBLIC] Lấy nhanh nhiều sản phẩm theo danh sách ID (dùng cho guest cart).
    /// Body: { ids: [1, 2, 3] }
    /// </summary>
    [HttpPost("batch")]
    [Tags(ApiTags.Public)]
    public async Task<ActionResult<ApiResponse<IEnumerable<ProductDto>>>> GetBatch(
        [FromBody] BatchProductIdsRequest body, CancellationToken ct)
    {
        if (body?.Ids == null || body.Ids.Count == 0)
            return Ok(ApiResponse<IEnumerable<ProductDto>>.SuccessResponse(System.Array.Empty<ProductDto>()));

        // Một truy vấn cho tối đa 100 Id (giữ thứ tự); Id không tồn tại hoặc sản phẩm ẩn bị bỏ qua như trước.
        // Kèm biến thể + giá bán cuối để giỏ khách hiển thị đúng số tiền sẽ tính.
        var includeHidden = await User.CanViewHiddenProductsAsync(_permissions, ct);
        var list = await _catalog.GetByIdsAsync(body.Ids, includeHidden, withVariants: true, ct);
        return Ok(ApiResponse<IEnumerable<ProductDto>>.SuccessResponse(list));
    }

    public class BatchProductIdsRequest
    {
        public List<int> Ids { get; set; } = new();
    }

    /// <summary>
    /// 👑 [ADMIN] Tạo sản phẩm mới
    /// </summary>
    [HttpPost("CreateProduct")]
    [HasPermission(Permissions.ProductsManage)]
    [Tags(ApiTags.Admin)]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Create([FromBody] CreateProductRequestDto requestDto)
    {
        var command = new CreateProductCommand(requestDto);
        var product = await _mediator.Send(command);
        return CreatedAtAction(
            nameof(GetById),
            new { id = product.Id },
            ApiResponse<ProductDto>.SuccessResponse(product, $"{EntityName} created successfully"));
    }

    /// <summary>
    /// 👑 [ADMIN] Cập nhật sản phẩm
    /// </summary>
    [HttpPut("UpdateProduct/{id}")]
    [HasPermission(Permissions.ProductsManage)]
    [Tags(ApiTags.Admin)]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Update(int id, [FromBody] UpdateProductRequestDto requestDto)
    {
        if (id != requestDto.Id)
        {
            return BadRequest(ApiResponse<ProductDto>.ErrorResponse("ID mismatch"));
        }

        var userId  = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : 0;
        var command = new UpdateProductCommand(requestDto, userId);
        var product = await _mediator.Send(command);
        return Ok(ApiResponse<ProductDto>.SuccessResponse(product, $"{EntityName} updated successfully"));
    }

    /// <summary>
    /// 👑 [ADMIN] Lịch sử thay đổi giá — audit log.
    /// </summary>
    [HttpGet("GetPriceHistory/{id}")]
    [HasPermission(Permissions.ProductsView)]
    [Tags(ApiTags.Admin)]
    public async Task<ActionResult<ApiResponse<IEnumerable<PriceHistoryDto>>>> GetPriceHistory(int id)
    {
        // Metadata luôn bắt đầu bằng {"productId":N,...} — khớp kèm dấu phẩy để Id 1 không lẫn Id 12, 13...
        var marker = $"\"productId\":{id},";
        var logs = await _db.ActivityLogs
            .Where(a => a.EventType == "PRICE_CHANGED" && a.Metadata!.Contains(marker))
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .Select(a => new PriceHistoryDto
            {
                LogId     = a.Id,
                ChangedAt = a.CreatedAt,
                ChangedBy = a.UserId,
                Metadata  = a.Metadata,
            })
            .ToListAsync();

        return Ok(ApiResponse<IEnumerable<PriceHistoryDto>>.SuccessResponse(logs));
    }

    /// <summary>
    /// 👑 [ADMIN] Xóa sản phẩm
    /// </summary>
    [HttpDelete("DeleteProduct/{id}")]
    [HasPermission(Permissions.ProductsManage)]
    [Tags(ApiTags.Admin)]
    public async Task<ActionResult<ApiResponse<int>>> Delete(int id)
    {
        var command = new DeleteProductCommand { Id = id };
        var result = await _mediator.Send(command);
        return Ok(new ApiResponse<int>
        {
            Success = true,
            Message = $"{EntityName} deleted successfully",
            Data = result
        });
    }
} 