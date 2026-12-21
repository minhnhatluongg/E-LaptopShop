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
    /// <summary>Quản lý tồn kho: danh sách, tổng quan, lịch sử xuất nhập, điều chỉnh, gợi ý nhập hàng.</summary>
    [Route("api/v1/inventory")]
    [Tags(ApiTags.Admin)]
    public class InventoryController : ApiV1ControllerBase
    {
        private readonly IInventoryAdminService _service;

        public InventoryController(IInventoryAdminService service) => _service = service;

        [HttpGet]
        [HasPermission(Permissions.InventoryView)]
        public async Task<ActionResult<ApiResponse<PagedResult<InventoryListItemDto>>>> GetAll([FromQuery] InventoryQueryParams query, CancellationToken ct)
            => Ok(ApiResponse<PagedResult<InventoryListItemDto>>.SuccessResponse(await _service.GetInventoryAsync(query, ct)));

        [HttpGet("summary")]
        [HasPermission(Permissions.InventoryView)]
        public async Task<ActionResult<ApiResponse<InventorySummaryDto>>> GetSummary(CancellationToken ct)
            => Ok(ApiResponse<InventorySummaryDto>.SuccessResponse(await _service.GetSummaryAsync(ct)));

        /// <summary>Lịch sử xuất nhập (kèm mã chứng từ: số đơn, số phiếu nhập, mã phiếu kiểm kho).</summary>
        [HttpGet("movements")]
        [HasPermission(Permissions.InventoryView)]
        public async Task<ActionResult<ApiResponse<PagedResult<InventoryMovementDto>>>> GetMovements([FromQuery] InventoryMovementQuery query, CancellationToken ct)
            => Ok(ApiResponse<PagedResult<InventoryMovementDto>>.SuccessResponse(await _service.GetMovementsAsync(query, ct)));

        /// <summary>Sản phẩm dưới điểm đặt hàng lại (tính cả hàng đang về) kèm số lượng gợi ý.</summary>
        [HttpGet("reorder-suggestions")]
        [HasPermission(Permissions.InventoryView, Permissions.PurchasingManage)]
        public async Task<ActionResult<ApiResponse<List<ReorderSuggestionDto>>>> GetReorderSuggestions([FromQuery] int take = 50, CancellationToken ct = default)
            => Ok(ApiResponse<List<ReorderSuggestionDto>>.SuccessResponse(await _service.GetReorderSuggestionsAsync(take, ct)));

        /// <summary>Điều chỉnh tồn. Body.variantId (tùy chọn) chọn dòng tồn của biến thể — phải thuộc sản phẩm (400 VARIANT_NOT_IN_PRODUCT);
        /// bỏ trống với sản phẩm nhiều biến thể không có mặc định → 422 VARIANT_REQUIRED.</summary>
        [HttpPost("products/{productId:int}/adjust")]
        [HasPermission(Permissions.InventoryAdjust)]
        public async Task<ActionResult<ApiResponse<InventoryListItemDto>>> Adjust(int productId, [FromBody] AdjustStockRequest request, CancellationToken ct)
            => Ok(ApiResponse<InventoryListItemDto>.SuccessResponse(
                await _service.AdjustAsync(User.GetUserIdOrZero(), productId, request, ct), "Đã điều chỉnh tồn kho."));

        /// <summary>Cài đặt mức tồn tối thiểu / điểm đặt hàng / vị trí. Body.variantId: như adjust.</summary>
        [HttpPut("products/{productId:int}/settings")]
        [HasPermission(Permissions.InventoryAdjust)]
        public async Task<ActionResult<ApiResponse<InventoryListItemDto>>> UpdateSettings(int productId, [FromBody] UpdateInventorySettingsRequest request, CancellationToken ct)
            => Ok(ApiResponse<InventoryListItemDto>.SuccessResponse(
                await _service.UpdateSettingsAsync(User.GetUserIdOrZero(), productId, request, ct), "Đã lưu cài đặt tồn kho."));
    }
}
