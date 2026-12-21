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
    /// 👑 Quản trị catalog đa nhóm: nhóm hàng, bộ thuộc tính theo nhóm/danh mục, thông số sản phẩm, giá/khuyến mãi, nổi bật.
    /// Mọi thao tác ghi có validate, transaction và ghi AuditLogs. Lỗi: 400 dữ liệu sai, 404 không thấy, 409 trùng/đang dùng, 422 vi phạm quy tắc.
    /// Thuộc tính + giá trị và biến thể: xem ProductVariantsController (api/v1/product-attributes, api/v1/products/{id}/variants, api/v1/variants/{id}).
    /// </summary>
    [Route("api/v1/admin/catalog")]
    [Tags(ApiTags.Admin)]
    public class AdminCatalogController : ApiV1ControllerBase
    {
        private readonly IAdminCatalogService _service;

        public AdminCatalogController(IAdminCatalogService service) => _service = service;

        // ───────────────────────────── Nhóm hàng ─────────────────────────────

        /// <summary>Danh sách nhóm (kể cả đang ngừng hoạt động).</summary>
        [HttpGet("groups")]
        [HasPermission(Permissions.CategoriesManage, Permissions.ProductsView)]
        public async Task<ActionResult<ApiResponse<List<AdminProductGroupDto>>>> GetGroups(CancellationToken ct)
            => Ok(ApiResponse<List<AdminProductGroupDto>>.SuccessResponse(await _service.GetGroupsAsync(ct)));

        [HttpGet("groups/{id:int}")]
        [HasPermission(Permissions.CategoriesManage, Permissions.ProductsView)]
        public async Task<ActionResult<ApiResponse<AdminProductGroupDto>>> GetGroup(int id, CancellationToken ct)
            => Ok(ApiResponse<AdminProductGroupDto>.SuccessResponse(await _service.GetGroupAsync(id, ct)));

        /// <summary>Tạo nhóm. Code: chữ thường a-z, số, gạch ngang (ví dụ "tai-nghe"), duy nhất (409), không đổi sau khi tạo.</summary>
        [HttpPost("groups")]
        [HasPermission(Permissions.CategoriesManage)]
        public async Task<ActionResult<ApiResponse<AdminProductGroupDto>>> CreateGroup([FromBody] CreateProductGroupRequest request, CancellationToken ct)
        {
            var created = await _service.CreateGroupAsync(User.GetUserIdOrZero(), request, ct);
            return CreatedAtAction(nameof(GetGroup), new { id = created.Id },
                ApiResponse<AdminProductGroupDto>.SuccessResponse(created, "Đã tạo nhóm hàng."));
        }

        /// <summary>Sửa tên/mô tả/icon/thứ tự/trạng thái. Code gửi kèm phải trùng mã hiện tại (400 nếu khác).</summary>
        [HttpPut("groups/{id:int}")]
        [HasPermission(Permissions.CategoriesManage)]
        public async Task<ActionResult<ApiResponse<AdminProductGroupDto>>> UpdateGroup(int id, [FromBody] UpdateProductGroupRequest request, CancellationToken ct)
            => Ok(ApiResponse<AdminProductGroupDto>.SuccessResponse(
                await _service.UpdateGroupAsync(User.GetUserIdOrZero(), id, request, ct), "Đã cập nhật nhóm hàng."));

        /// <summary>Bật/tắt nhóm. Nhóm tắt → sản phẩm của nhóm không hiện ở cửa hàng. Nhóm laptop không tắt được (422).</summary>
        [HttpPatch("groups/{id:int}/status")]
        [HasPermission(Permissions.CategoriesManage)]
        public async Task<ActionResult<ApiResponse<AdminProductGroupDto>>> SetGroupStatus(int id, [FromBody] SetActiveRequest request, CancellationToken ct)
            => Ok(ApiResponse<AdminProductGroupDto>.SuccessResponse(
                await _service.SetGroupActiveAsync(User.GetUserIdOrZero(), id, request?.IsActive ?? false, ct), "Đã cập nhật trạng thái nhóm."));

        [HttpPatch("groups/{id:int}/activate")]
        [HasPermission(Permissions.CategoriesManage)]
        public async Task<ActionResult<ApiResponse<AdminProductGroupDto>>> ActivateGroup(int id, CancellationToken ct)
            => Ok(ApiResponse<AdminProductGroupDto>.SuccessResponse(
                await _service.SetGroupActiveAsync(User.GetUserIdOrZero(), id, true, ct), "Đã bật nhóm hàng."));

        [HttpPatch("groups/{id:int}/deactivate")]
        [HasPermission(Permissions.CategoriesManage)]
        public async Task<ActionResult<ApiResponse<AdminProductGroupDto>>> DeactivateGroup(int id, CancellationToken ct)
            => Ok(ApiResponse<AdminProductGroupDto>.SuccessResponse(
                await _service.SetGroupActiveAsync(User.GetUserIdOrZero(), id, false, ct), "Đã tắt nhóm hàng."));

        /// <summary>Xóa nhóm chưa có danh mục nào (409 nếu còn danh mục). Nhóm laptop không xóa được (422).</summary>
        [HttpDelete("groups/{id:int}")]
        [HasPermission(Permissions.CategoriesManage)]
        public async Task<ActionResult<ApiResponse<int>>> DeleteGroup(int id, CancellationToken ct)
        {
            await _service.DeleteGroupAsync(User.GetUserIdOrZero(), id, ct);
            return Ok(ApiResponse<int>.SuccessResponse(id, "Đã xóa nhóm hàng."));
        }

        // ───────────────────────────── Bộ thuộc tính ─────────────────────────────

        /// <summary>
        /// Bộ thuộc tính của nhóm (categoryId bỏ trống) hoặc dòng riêng của một danh mục (categoryId) kèm bộ hiệu lực (effective).
        /// </summary>
        [HttpGet("groups/{groupId:int}/attributes")]
        [HasPermission(Permissions.ProductsView, Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<AttributeSetDto>>> GetAttributeSet(int groupId, [FromQuery] int? categoryId, CancellationToken ct)
            => Ok(ApiResponse<AttributeSetDto>.SuccessResponse(await _service.GetAttributeSetAsync(groupId, categoryId, ct)));

        /// <summary>
        /// Thay toàn bộ bộ thuộc tính của (nhóm, danh mục?) trong một transaction. Thuộc tính phải tồn tại;
        /// DisplayTemplate ≤ 100 ký tự, chỉ placeholder {value}; IsVariantOption chỉ cho Option/MultiOption.
        /// </summary>
        [HttpPut("groups/{groupId:int}/attributes")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<AttributeSetDto>>> ReplaceAttributeSet(int groupId, [FromQuery] int? categoryId,
            [FromBody] ReplaceAttributeSetRequest request, CancellationToken ct)
            => Ok(ApiResponse<AttributeSetDto>.SuccessResponse(
                await _service.ReplaceAttributeSetAsync(User.GetUserIdOrZero(), groupId, categoryId, request, ct), "Đã lưu bộ thuộc tính."));

        // ───────────────────────────── Thông số sản phẩm ─────────────────────────────

        /// <summary>Thông số theo bộ thuộc tính hiệu lực của sản phẩm (nhóm suy từ danh mục, không danh mục = laptop) + giá trị hợp lệ.</summary>
        [HttpGet("products/{id:int}/specs")]
        [HasPermission(Permissions.ProductsView, Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<AdminProductSpecsDto>>> GetSpecs(int id, CancellationToken ct)
            => Ok(ApiResponse<AdminProductSpecsDto>.SuccessResponse(await _service.GetProductSpecsAsync(id, ct)));

        /// <summary>
        /// Thay toàn bộ thông số. Body = mảng [{attributeCode|attributeId, valueIds|valueSlugs|text|number|bool}].
        /// Thuộc tính ngoài bộ của nhóm → 422; sai kiểu / giá trị không thuộc thuộc tính / số ngoài Min–Max → 400;
        /// thiếu thuộc tính bắt buộc → 422 (draft=true để bỏ qua).
        /// </summary>
        [HttpPut("products/{id:int}/specs")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<AdminProductSpecsDto>>> ReplaceSpecs(int id, [FromBody] List<ProductSpecInput> items,
            [FromQuery] bool draft = false, CancellationToken ct = default)
            => Ok(ApiResponse<AdminProductSpecsDto>.SuccessResponse(
                await _service.ReplaceProductSpecsAsync(User.GetUserIdOrZero(), id, items ?? new List<ProductSpecInput>(), draft, ct),
                draft ? "Đã lưu nháp thông số." : "Đã lưu thông số."));

        // ───────────────────────────── Giá / khuyến mãi / nổi bật ─────────────────────────────

        [HttpGet("products/{id:int}/pricing")]
        [HasPermission(Permissions.ProductsView, Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductPricingDto>>> GetPricing(int id, CancellationToken ct)
            => Ok(ApiResponse<ProductPricingDto>.SuccessResponse(await _service.GetPricingAsync(id, ct)));

        /// <summary>
        /// Giá/khuyến mãi. Không có biến thể đang bán: {listPrice?, discountPercent?} (0–100, 2 chữ số).
        /// Có biến thể: {variants:[{id, price, compareAtPrice}]} (price = giá bán cuối, compareAtPrice ≥ price).
        /// Ghi AuditLogs + ActivityLogs PRICE_CHANGED (hiện ở GET Products/GetPriceHistory/{id}).
        /// </summary>
        [HttpPut("products/{id:int}/pricing")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductPricingDto>>> UpdatePricing(int id, [FromBody] UpdateProductPricingRequest request, CancellationToken ct)
            => Ok(ApiResponse<ProductPricingDto>.SuccessResponse(
                await _service.UpdatePricingAsync(User.GetUserIdOrZero(), id, request, ct), "Đã cập nhật giá."));

        [HttpPatch("products/{id:int}/featured")]
        [HasPermission(Permissions.ProductsManage)]
        public async Task<ActionResult<ApiResponse<ProductFeaturedDto>>> SetFeatured(int id, [FromBody] SetFeaturedRequest request, CancellationToken ct)
            => Ok(ApiResponse<ProductFeaturedDto>.SuccessResponse(
                await _service.SetFeaturedAsync(User.GetUserIdOrZero(), id, request?.IsFeatured ?? false, ct),
                request?.IsFeatured == true ? "Đã đánh dấu nổi bật." : "Đã bỏ nổi bật."));
    }
}
