using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    /// <summary>
    /// Thuộc tính (RAM, SSD, màu, DPI...) + giá trị, và biến thể bán được của sản phẩm.
    /// Ghi đi qua IAdminCatalogService: validate, transaction, audit, dòng tồn kho theo biến thể, đồng bộ giá bản sao của sản phẩm.
    /// Lỗi trả theo envelope lỗi chung: 400 dữ liệu sai, 403 thiếu quyền, 404 không thấy, 409 trùng/đang dùng, 422 vi phạm quy tắc.
    /// </summary>
    [Route("api/v1")]
    public class ProductVariantsController : ApiV1ControllerBase
    {
        private readonly IProductAttributeRepository _attrRepo;
        private readonly IAdminCatalogService _catalogAdmin;
        private readonly ICatalogService _catalog;
        private readonly IPermissionService _permissions;
        private readonly ILogger<ProductVariantsController> _logger;

        public ProductVariantsController(
            IProductAttributeRepository attrRepo,
            IAdminCatalogService catalogAdmin,
            ICatalogService catalog,
            IPermissionService permissions,
            ILogger<ProductVariantsController> logger)
        {
            _attrRepo     = attrRepo;
            _catalogAdmin = catalogAdmin;
            _catalog      = catalog;
            _permissions  = permissions;
            _logger       = logger;
        }

        private int GetUserId() => User.GetUserIdOrZero();

        // ─── Attributes ──────────────────────────────────────────────────────

        /// <summary>
        /// 🔓 [PUBLIC] Lấy attributes kèm values (RAM, SSD, Color, ...), có DataType/Unit/Min/Max và slug giá trị.
        /// includeInactive=true chỉ có tác dụng với người có quyền products.view (màn quản trị).
        /// </summary>
        [HttpGet("product-attributes")]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<IEnumerable<ProductAttributeDto>>>> GetAttributes(
            [FromQuery] bool includeInactive = false, CancellationToken ct = default)
        {
            var staff = includeInactive && await User.CanViewHiddenProductsAsync(_permissions, ct);
            var dtos  = await _catalogAdmin.GetAttributesAsync(staff, ct);
            return Ok(ApiResponse<IEnumerable<ProductAttributeDto>>.SuccessResponse(dtos));
        }

        /// <summary>
        /// 👑 [ADMIN] Tạo attribute mới. DataType: Text | Number | Boolean | Option (mặc định) | MultiOption;
        /// Unit, Description, MinValue/MaxValue (chỉ Number). Slug bỏ trống → sinh từ Name. Slug trùng → 409.
        /// </summary>
        [HttpPost("product-attributes")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductAttributeDto>>> CreateAttribute(
            [FromBody] CreateAttributeDto dto, CancellationToken ct)
        {
            var saved = await _catalogAdmin.CreateAttributeAsync(GetUserId(), dto, ct);
            return Ok(ApiResponse<ProductAttributeDto>.SuccessResponse(saved));
        }

        /// <summary>
        /// 👑 [ADMIN] Sửa attribute. Name/Slug/DataType/IsActive null = giữ nguyên; Unit/Description/MinValue/MaxValue thay theo body.
        /// Đổi DataType khi đã có thông số sản phẩm → 409.
        /// </summary>
        [HttpPut("product-attributes/{attributeId:int}")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductAttributeDto>>> UpdateAttribute(
            int attributeId, [FromBody] UpdateAttributeDto dto, CancellationToken ct)
        {
            var saved = await _catalogAdmin.UpdateAttributeAsync(GetUserId(), attributeId, dto, ct);
            return Ok(ApiResponse<ProductAttributeDto>.SuccessResponse(saved, "Đã cập nhật thuộc tính."));
        }

        /// <summary>👑 [ADMIN] Xóa attribute chưa được dùng (bộ thuộc tính, thông số, biến thể). Đang dùng → 409.</summary>
        [HttpDelete("product-attributes/{attributeId:int}")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<int>>> DeleteAttribute(int attributeId, CancellationToken ct)
        {
            if (!await _catalogAdmin.DeleteAttributeAsync(GetUserId(), attributeId, ct))
                throw new NotFoundException($"Không tìm thấy thuộc tính #{attributeId}.", new { attributeId }, "ATTRIBUTE_NOT_FOUND");
            return Ok(ApiResponse<int>.SuccessResponse(attributeId, "Đã xóa thuộc tính."));
        }

        /// <summary>
        /// 👑 [ADMIN] Thêm giá trị vào attribute Option/MultiOption (ví dụ: thêm "32GB" vào "RAM").
        /// Slug bỏ trống → sinh ASCII từ Value; slug/giá trị trùng trong thuộc tính → 409.
        /// </summary>
        [HttpPost("product-attributes/{attributeId:int}/values")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductAttributeValueDto>>> AddValue(
            int attributeId, [FromBody] CreateAttributeValueDto dto, CancellationToken ct)
        {
            var saved = await _catalogAdmin.AddAttributeValueAsync(GetUserId(), attributeId, dto, ct);
            return Ok(ApiResponse<ProductAttributeValueDto>.SuccessResponse(saved));
        }

        /// <summary>👑 [ADMIN] Sửa giá trị attribute (Value, Slug — "" để sinh lại, DisplayOrder).</summary>
        [HttpPut("product-attributes/values/{valueId:int}")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductAttributeValueDto>>> UpdateValue(
            int valueId, [FromBody] UpdateAttributeValueDto dto, CancellationToken ct)
        {
            var saved = await _catalogAdmin.UpdateAttributeValueAsync(GetUserId(), valueId, dto, ct);
            return Ok(ApiResponse<ProductAttributeValueDto>.SuccessResponse(saved, "Đã cập nhật giá trị."));
        }

        /// <summary>👑 [ADMIN] Xoá giá trị attribute. Đang dùng bởi thông số/biến thể → 409.</summary>
        [HttpDelete("product-attributes/values/{valueId:int}")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<int>>> DeleteValue(int valueId, CancellationToken ct)
        {
            var ok = await _catalogAdmin.DeleteAttributeValueAsync(GetUserId(), valueId, ct);
            return Ok(new ApiResponse<int> { Success = ok, Data = valueId, Message = ok ? "Deleted" : "Not found" });
        }

        // ─── Variants ────────────────────────────────────────────────────────

        /// <summary>
        /// 🔓 [PUBLIC] Lấy variants của sản phẩm.
        /// Khách: chỉ sản phẩm đang hiển thị công khai (404 nếu ẩn), chỉ biến thể đang bán, không có giá vốn.
        /// Người có quyền products.view: mọi biến thể kèm giá vốn.
        /// </summary>
        [HttpGet("products/{productId:int}/variants")]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<IEnumerable<ProductVariantDto>>>> GetByProduct(
            int productId, CancellationToken ct)
        {
            var staff = await User.CanViewHiddenProductsAsync(_permissions, ct);
            if (!staff && !await _catalog.IsPubliclyVisibleAsync(productId, ct))
                throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");
            var dtos = await _catalogAdmin.GetVariantsAsync(productId, staff, ct);
            return Ok(ApiResponse<IEnumerable<ProductVariantDto>>.SuccessResponse(dtos));
        }

        /// <summary>
        /// 👑 [ADMIN] Tạo một variant. StockQuantity = tồn đầu kỳ (tạo dòng Inventories của biến thể + lịch sử kho).
        /// SKU/Barcode trùng → 409; CompareAtPrice &lt; Price → 400; ImageId phải là ảnh của sản phẩm.
        /// </summary>
        [HttpPost("products/{productId:int}/variants")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductVariantDto>>> Create(
            int productId, [FromBody] CreateVariantDto dto, CancellationToken ct)
        {
            var created = await _catalogAdmin.CreateVariantsAsync(GetUserId(), productId, new[] { dto }, false, ct);
            return Ok(ApiResponse<ProductVariantDto>.SuccessResponse(created.First(), "Đã tạo biến thể."));
        }

        /// <summary>👑 [ADMIN] Xem preview matrix trước khi tạo (Cartesian product).</summary>
        [HttpPost("products/{productId:int}/variants/preview")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<IEnumerable<VariantPreviewDto>>>> PreviewMatrix(
            int productId, [FromBody] GenerateVariantMatrixDto dto, CancellationToken ct)
        {
            try
            {
                var previews = await GeneratePreviewsAsync(productId, dto, ct);
                return Ok(ApiResponse<IEnumerable<VariantPreviewDto>>.SuccessResponse(previews));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating variant preview");
                return BadRequest(ApiResponse<IEnumerable<VariantPreviewDto>>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// 👑 [ADMIN] Tạo hàng loạt variants (bulk save) trong một transaction — lỗi một dòng thì không tạo dòng nào.
        /// Dùng sau khi admin confirm preview + điều chỉnh giá/stock. ClearExisting: biến thể cũ chưa phát sinh giao dịch bị xóa,
        /// còn lại chuyển ngừng bán.
        /// </summary>
        [HttpPost("products/{productId:int}/variants/bulk")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<IEnumerable<ProductVariantDto>>>> BulkSave(
            int productId, [FromBody] BulkSaveVariantsDto dto, CancellationToken ct)
        {
            var created = await _catalogAdmin.CreateVariantsAsync(
                GetUserId(), productId, dto?.Variants ?? new List<CreateVariantDto>(), dto?.ClearExisting ?? false, ct);
            return Ok(ApiResponse<IEnumerable<ProductVariantDto>>.SuccessResponse(created,
                $"Đã tạo {created.Count} biến thể thành công"));
        }

        /// <summary>
        /// 👑 [ADMIN] Cập nhật variant (giá, SKU, tên, ảnh, mặc định, thứ tự, thuộc tính...).
        /// StockQuantity khác tồn hiện tại → ghi điều chỉnh kho qua sổ kho (cần thêm quyền inventory.adjust, nếu không → 403).
        /// </summary>
        [HttpPut("variants/{id:int}")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<ProductVariantDto>>> Update(
            int id, [FromBody] UpdateVariantDto dto, CancellationToken ct)
        {
            var updated = await _catalogAdmin.UpdateVariantAsync(GetUserId(), id, dto, ct);
            if (updated == null) return NotFound(ApiResponse<ProductVariantDto>.ErrorResponse("Không tìm thấy biến thể"));
            return Ok(ApiResponse<ProductVariantDto>.SuccessResponse(updated));
        }

        /// <summary>
        /// 👑 [ADMIN] Xoá một variant. Biến thể đã có đơn hàng / đang trong giỏ / có lịch sử kho hoặc còn tồn
        /// → không xóa mà chuyển ngừng bán (IsActive = false); Message nói rõ kết quả.
        /// </summary>
        [HttpDelete("variants/{id:int}")]
        [HasPermission(Permissions.ProductsManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<int>>> Delete(int id, CancellationToken ct)
        {
            var result = await _catalogAdmin.DeleteVariantAsync(GetUserId(), id, ct);
            if (result == null)
                return Ok(new ApiResponse<int> { Success = false, Data = id, Message = "Not found" });
            return Ok(new ApiResponse<int> { Success = true, Data = id, Message = result.Message });
        }

        // ─── Helpers ─────────────────────────────────────────────────────────

        private async Task<List<VariantPreviewDto>> GeneratePreviewsAsync(
            int productId,
            GenerateVariantMatrixDto dto,
            CancellationToken ct)
        {
            // Resolve all AttributeValue entities
            var allIds     = dto.AttributeGroups.SelectMany(g => g).Distinct().ToList();
            var allValues  = new List<ProductAttributeValue>();
            foreach (var id in allIds)
            {
                var v = await _attrRepo.GetValueByIdAsync(id, ct);
                if (v != null) allValues.Add(v);
            }

            // Cartesian product of attribute groups
            var groups = dto.AttributeGroups
                .Select(group => group
                    .Select(id => allValues.FirstOrDefault(v => v.Id == id))
                    .Where(v => v != null)
                    .Select(v => v!)
                    .ToList())
                .Where(g => g.Count > 0)
                .ToList();

            var combinations = CartesianProduct(groups);

            var previews = new List<VariantPreviewDto>();
            int idx = 1;
            foreach (var combo in combinations)
            {
                var label   = string.Join(" / ", combo.Select(v => v.Value));
                var skuPart = string.Join("-", combo.Select(v => v.Value.Replace(" ", "").ToUpper()[..Math.Min(v.Value.Length, 4)]));
                var sku     = string.IsNullOrWhiteSpace(dto.SkuPrefix)
                    ? $"VAR-{productId}-{skuPart}-{idx:D2}"
                    : $"{dto.SkuPrefix}-{skuPart}";

                previews.Add(new VariantPreviewDto
                {
                    SKU            = sku,
                    Attributes     = combo.Select(v => new ProductAttributeValueDto
                    {
                        Id            = v.Id,
                        AttributeId   = v.AttributeId,
                        AttributeName = v.Attribute?.Name ?? "",
                        AttributeCode = v.Attribute?.Slug,
                        Value         = v.Value,
                        Slug          = v.Slug,
                        DisplayOrder  = v.DisplayOrder,
                    }).ToList(),
                    AttributeLabel    = label,
                    Price             = dto.DefaultPrice,
                    StockQuantity     = dto.DefaultStock,
                    AttributeValueIds = combo.Select(v => v.Id).ToList(),
                });
                idx++;
            }
            return previews;
        }

        private static IEnumerable<List<T>> CartesianProduct<T>(List<List<T>> groups)
        {
            IEnumerable<List<T>> result = new[] { new List<T>() };
            foreach (var group in groups)
            {
                result = result.SelectMany(
                    combo => group,
                    (combo, item) => combo.Concat(new[] { item }).ToList());
            }
            return result;
        }
    }
}
