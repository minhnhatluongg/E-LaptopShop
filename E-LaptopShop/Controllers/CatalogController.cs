using System.Globalization;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_LaptopShop.Controllers
{
    /// <summary>
    /// 🔓 [PUBLIC] Duyệt catalog đa nhóm (laptop, PC, ghế gaming, chuột, bàn phím).
    /// Chỉ trả sản phẩm/danh mục/nhóm đang hoạt động; không trả giá vốn hay tồn nội bộ.
    /// </summary>
    [AllowAnonymous]
    [Tags(ApiTags.Public)]
    public class CatalogController : ApiV1ControllerBase
    {
        private readonly ICatalogService _catalog;

        public CatalogController(ICatalogService catalog)
        {
            _catalog = catalog;
        }

        /// <summary>Nhóm hàng theo thứ tự hiển thị, kèm số sản phẩm đang bán.</summary>
        [HttpGet("groups")]
        public async Task<ActionResult<ApiResponse<List<ProductGroupDto>>>> Groups(CancellationToken ct) =>
            Ok(ApiResponse<List<ProductGroupDto>>.SuccessResponse(await _catalog.GetGroupsAsync(ct)));

        /// <summary>Cây danh mục theo nhóm (group bỏ trống hoặc "all" = mọi nhóm).</summary>
        [HttpGet("categories/tree")]
        public async Task<ActionResult<ApiResponse<List<GroupCategoryTreeDto>>>> CategoryTree([FromQuery] string? group, CancellationToken ct) =>
            Ok(ApiResponse<List<GroupCategoryTreeDto>>.SuccessResponse(await _catalog.GetCategoryTreeAsync(group, ct)));

        /// <summary>
        /// Bộ lọc khả dụng của một nhóm: khoảng giá bán, thương hiệu, thuộc tính IsFilterable (lựa chọn + số sản phẩm,
        /// hoặc min/max cho thuộc tính số). Dùng Key trả về trong attr=code:key của GetAllProducts.
        /// </summary>
        [HttpGet("filters")]
        public async Task<ActionResult<ApiResponse<CatalogFiltersDto>>> Filters(
            [FromQuery] string group, [FromQuery] int? categoryId, [FromQuery] bool includeSubcategories = true, CancellationToken ct = default) =>
            Ok(ApiResponse<CatalogFiltersDto>.SuccessResponse(await _catalog.GetFiltersAsync(group, categoryId, includeSubcategories, ct)));

        /// <summary>Tìm nhanh (gợi ý khi gõ) trên mọi nhóm hoặc một nhóm; không phân biệt dấu.</summary>
        [HttpGet("search/quick")]
        public async Task<ActionResult<ApiResponse<QuickSearchResultDto>>> QuickSearch(
            [FromQuery] string? q, [FromQuery] string? group, [FromQuery] int limit = 8, CancellationToken ct = default)
        {
            if ((q ?? "").Trim().Length > 100)
                throw new ValidationException("Từ khóa tối đa 100 ký tự.");
            return Ok(ApiResponse<QuickSearchResultDto>.SuccessResponse(await _catalog.QuickSearchAsync(q ?? "", group, limit, ct)));
        }

        /// <summary>Sản phẩm cùng nhóm (ưu tiên cùng danh mục, cùng thương hiệu, giá gần).</summary>
        [HttpGet("products/{id:int}/related")]
        public async Task<ActionResult<ApiResponse<List<ProductDto>>>> Related(int id, [FromQuery] int limit = 8, CancellationToken ct = default) =>
            Ok(ApiResponse<List<ProductDto>>.SuccessResponse(await _catalog.GetRelatedAsync(id, limit, ct)));

        /// <summary>
        /// So sánh tối đa 3 sản phẩm cùng nhóm: ids=1,2,3 (hoặc lặp ids=1&amp;ids=2). Ô thiếu dữ liệu trả IsMissing = true.
        /// Khác nhóm → 422 COMPARE_DIFFERENT_GROUPS.
        /// </summary>
        [HttpGet("compare")]
        public async Task<ActionResult<ApiResponse<CompareResultDto>>> Compare([FromQuery] List<string>? ids, CancellationToken ct)
        {
            var parsed = new List<int>();
            foreach (var part in (ids ?? new List<string>()).SelectMany(x => (x ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            {
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                    throw new ValidationException($"Id sản phẩm không hợp lệ: '{part}'.");
                parsed.Add(id);
            }
            return Ok(ApiResponse<CompareResultDto>.SuccessResponse(await _catalog.CompareAsync(parsed, ct)));
        }

        /// <summary>
        /// Trang chủ: banner, nhóm theo thứ tự (kèm vài sản phẩm), nổi bật, đang giảm giá, bán chạy trong N ngày
        /// (đơn Confirmed→Completed, bỏ quà 0đ). Thiếu dữ liệu bán thì bù hàng nổi bật/mới và ghi đúng nhãn nguồn.
        /// </summary>
        [HttpGet("home")]
        public async Task<ActionResult<ApiResponse<CatalogHomeDto>>> Home([FromQuery] int days = 30, [FromQuery] int limit = 8, CancellationToken ct = default) =>
            Ok(ApiResponse<CatalogHomeDto>.SuccessResponse(await _catalog.GetHomeAsync(days, limit, ct)));
    }
}
