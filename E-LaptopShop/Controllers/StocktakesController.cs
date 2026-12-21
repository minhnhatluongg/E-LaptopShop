using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Authorization;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Mvc;

namespace E_LaptopShop.Controllers
{
    /// <summary>
    /// Phiếu kiểm kho. Người kiểm kho (inventory.stocktake) tạo phiếu, nhập số đếm, gửi duyệt;
    /// người có inventory.adjust duyệt (cân bằng kho) hoặc trả lại. Người đã đếm không tự duyệt được.
    /// </summary>
    [Route("api/v1/stocktakes")]
    [Tags(ApiTags.Admin)]
    public class StocktakesController : ApiV1ControllerBase
    {
        private readonly IInventoryAdminService _service;

        public StocktakesController(IInventoryAdminService service) => _service = service;

        private int Me => User.GetUserIdOrZero();

        [HttpGet]
        [HasPermission(Permissions.InventoryView, Permissions.InventoryStocktake)]
        public async Task<ActionResult<ApiResponse<PagedResult<StocktakeListItemDto>>>> GetAll(
            [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
            => Ok(ApiResponse<PagedResult<StocktakeListItemDto>>.SuccessResponse(await _service.GetStocktakesAsync(status, page, pageSize, ct)));

        [HttpGet("{id:int}")]
        [HasPermission(Permissions.InventoryView, Permissions.InventoryStocktake)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> Get(int id, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.GetStocktakeAsync(id, ct)));

        [HttpPost]
        [HasPermission(Permissions.InventoryStocktake)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> Create([FromBody] CreateStocktakeRequest request, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.CreateStocktakeAsync(Me, request, ct), "Đã tạo phiếu kiểm kho."));

        [HttpPut("{id:int}/counts")]
        [HasPermission(Permissions.InventoryStocktake)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> SaveCounts(int id, [FromBody] SaveStocktakeCountsRequest request, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.SaveCountsAsync(Me, id, request, ct), "Đã lưu số đếm."));

        [HttpPost("{id:int}/submit")]
        [HasPermission(Permissions.InventoryStocktake)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> Submit(int id, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.SubmitStocktakeAsync(Me, id, ct), "Đã gửi duyệt."));

        [HttpPost("{id:int}/approve")]
        [HasPermission(Permissions.InventoryAdjust)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> Approve(int id, [FromBody] ReviewStocktakeRequest request, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.ApproveStocktakeAsync(Me, id, request, ct), "Đã duyệt và cân bằng tồn kho."));

        [HttpPost("{id:int}/reject")]
        [HasPermission(Permissions.InventoryAdjust)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> Reject(int id, [FromBody] ReviewStocktakeRequest request, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.RejectStocktakeAsync(Me, id, request, ct), "Đã trả lại phiếu để kiểm đếm lại."));

        [HttpPost("{id:int}/cancel")]
        [HasPermission(Permissions.InventoryStocktake, Permissions.InventoryAdjust)]
        public async Task<ActionResult<ApiResponse<StocktakeDetailDto>>> Cancel(int id, [FromBody] ReviewStocktakeRequest request, CancellationToken ct)
            => Ok(ApiResponse<StocktakeDetailDto>.SuccessResponse(await _service.CancelStocktakeAsync(Me, id, request, ct), "Đã hủy phiếu."));
    }
}
