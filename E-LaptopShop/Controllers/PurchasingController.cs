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
    /// <summary>Nhà cung cấp.</summary>
    [Route("api/v1/suppliers")]
    [Tags(ApiTags.Admin)]
    public class SuppliersController : ApiV1ControllerBase
    {
        private readonly IPurchasingService _service;

        public SuppliersController(IPurchasingService service) => _service = service;

        [HttpGet]
        [HasPermission(Permissions.SuppliersManage, Permissions.PurchasingView, Permissions.PurchasingManage)]
        public async Task<ActionResult<ApiResponse<List<SupplierDto>>>> GetAll([FromQuery] string? search, [FromQuery] bool? active, CancellationToken ct)
            => Ok(ApiResponse<List<SupplierDto>>.SuccessResponse(await _service.GetSuppliersAsync(search, active, ct)));

        [HttpPost]
        [HasPermission(Permissions.SuppliersManage)]
        public async Task<ActionResult<ApiResponse<SupplierDto>>> Create([FromBody] UpsertSupplierRequest request, CancellationToken ct)
            => Ok(ApiResponse<SupplierDto>.SuccessResponse(await _service.CreateSupplierAsync(request, ct), "Đã thêm nhà cung cấp."));

        [HttpPut("{id:int}")]
        [HasPermission(Permissions.SuppliersManage)]
        public async Task<ActionResult<ApiResponse<SupplierDto>>> Update(int id, [FromBody] UpsertSupplierRequest request, CancellationToken ct)
            => Ok(ApiResponse<SupplierDto>.SuccessResponse(await _service.UpdateSupplierAsync(id, request, ct), "Đã cập nhật nhà cung cấp."));
    }

    /// <summary>Phiếu nhập hàng từ nhà cung cấp: lập phiếu → nhận hàng (một phần/đủ) → cộng tồn kho.</summary>
    [Route("api/v1/purchase-orders")]
    [Tags(ApiTags.Admin)]
    public class PurchaseOrdersController : ApiV1ControllerBase
    {
        private readonly IPurchasingService _service;

        public PurchaseOrdersController(IPurchasingService service) => _service = service;

        private int Me => User.GetUserIdOrZero();

        [HttpGet]
        [HasPermission(Permissions.PurchasingView, Permissions.PurchasingManage, Permissions.PurchasingReceive)]
        public async Task<ActionResult<ApiResponse<PagedResult<PurchaseOrderListItemDto>>>> GetAll([FromQuery] PurchaseOrderQuery query, CancellationToken ct)
            => Ok(ApiResponse<PagedResult<PurchaseOrderListItemDto>>.SuccessResponse(await _service.GetPurchaseOrdersAsync(query, ct)));

        [HttpGet("{id:int}")]
        [HasPermission(Permissions.PurchasingView, Permissions.PurchasingManage, Permissions.PurchasingReceive)]
        public async Task<ActionResult<ApiResponse<PurchaseOrderDetailDto>>> Get(int id, CancellationToken ct)
            => Ok(ApiResponse<PurchaseOrderDetailDto>.SuccessResponse(await _service.GetPurchaseOrderAsync(id, ct)));

        [HttpPost]
        [HasPermission(Permissions.PurchasingManage)]
        public async Task<ActionResult<ApiResponse<PurchaseOrderDetailDto>>> Create([FromBody] UpsertPurchaseOrderRequest request, CancellationToken ct)
            => Ok(ApiResponse<PurchaseOrderDetailDto>.SuccessResponse(await _service.CreatePurchaseOrderAsync(Me, request, ct), "Đã lập phiếu nhập."));

        [HttpPut("{id:int}")]
        [HasPermission(Permissions.PurchasingManage)]
        public async Task<ActionResult<ApiResponse<PurchaseOrderDetailDto>>> Update(int id, [FromBody] UpsertPurchaseOrderRequest request, CancellationToken ct)
            => Ok(ApiResponse<PurchaseOrderDetailDto>.SuccessResponse(await _service.UpdatePurchaseOrderAsync(Me, id, request, ct), "Đã cập nhật phiếu nhập."));

        [HttpPost("{id:int}/receive")]
        [HasPermission(Permissions.PurchasingReceive)]
        public async Task<ActionResult<ApiResponse<PurchaseOrderDetailDto>>> Receive(int id, [FromBody] ReceivePurchaseOrderRequest request, CancellationToken ct)
            => Ok(ApiResponse<PurchaseOrderDetailDto>.SuccessResponse(await _service.ReceiveAsync(Me, id, request, ct), "Đã nhận hàng và cộng tồn kho."));

        public class CancelPurchaseOrderRequest { public string? Reason { get; set; } }

        /// <summary>Hủy phiếu chưa nhận gì, hoặc đóng phiếu đã nhận một phần (không chờ phần còn lại nữa).</summary>
        [HttpPost("{id:int}/cancel")]
        [HasPermission(Permissions.PurchasingManage)]
        public async Task<ActionResult<ApiResponse<PurchaseOrderDetailDto>>> Cancel(int id, [FromBody] CancelPurchaseOrderRequest request, CancellationToken ct)
            => Ok(ApiResponse<PurchaseOrderDetailDto>.SuccessResponse(await _service.CancelOrCloseAsync(Me, id, request.Reason, ct), "Đã cập nhật trạng thái phiếu."));
    }
}
