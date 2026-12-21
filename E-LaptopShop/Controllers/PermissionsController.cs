using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Authorization;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_LaptopShop.Controllers
{
    /// <summary>Phân quyền: danh mục quyền, ma trận vai trò × quyền, quyền của tôi, nhật ký thao tác.</summary>
    [Route("api/v1/permissions")]
    public class PermissionsController : ApiV1ControllerBase
    {
        private readonly IPermissionService _permissions;
        private readonly IAuditLogger _audit;

        public PermissionsController(IPermissionService permissions, IAuditLogger audit)
        {
            _permissions = permissions;
            _audit = audit;
        }

        /// <summary>Quyền của người đang đăng nhập. FE dùng để quyết định menu/nút nào được hiển thị.</summary>
        [HttpGet("me")]
        [Authorize]
        [Tags(ApiTags.Customer)]
        public async Task<ActionResult<ApiResponse<MyPermissionsDto>>> GetMine(CancellationToken ct)
        {
            var result = await _permissions.GetMyPermissionsAsync(User.GetUserIdOrZero(), ct);
            return Ok(ApiResponse<MyPermissionsDto>.SuccessResponse(result));
        }

        /// <summary>Danh mục quyền, nhóm theo khu vực quản trị.</summary>
        [HttpGet("catalog")]
        [HasPermission(Permissions.RolesView, Permissions.RolesManage)]
        [Tags(ApiTags.Admin)]
        public ActionResult<ApiResponse<IReadOnlyList<PermissionGroup>>> GetCatalog()
            => Ok(ApiResponse<IReadOnlyList<PermissionGroup>>.SuccessResponse(_permissions.GetCatalog()));

        /// <summary>Ma trận: mỗi vai trò và các quyền đang có (kèm quyền mặc định để so sánh).</summary>
        [HttpGet("roles")]
        [HasPermission(Permissions.RolesView, Permissions.RolesManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<List<RolePermissionsDto>>>> GetMatrix(CancellationToken ct)
            => Ok(ApiResponse<List<RolePermissionsDto>>.SuccessResponse(await _permissions.GetMatrixAsync(ct)));

        /// <summary>Thay toàn bộ quyền của một vai trò. Có hiệu lực ngay ở request kế tiếp của nhân viên thuộc vai trò đó.</summary>
        [HttpPut("roles/{roleId:int}")]
        [HasPermission(Permissions.RolesManage)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<RolePermissionsDto>>> UpdateRole(
            int roleId, [FromBody] UpdateRolePermissionsRequest request, CancellationToken ct)
        {
            var result = await _permissions.UpdateRolePermissionsAsync(User.GetUserIdOrZero(), roleId, request.Permissions, ct);
            return Ok(ApiResponse<RolePermissionsDto>.SuccessResponse(result, $"Đã cập nhật quyền cho vai trò {result.RoleName}."));
        }

        /// <summary>Nhật ký thao tác quản trị (đổi quyền, gán vai trò, chỉnh kho, nhận hàng, duyệt kiểm kho, đăng bài...).</summary>
        [HttpGet("/api/v1/audit-logs")]
        [HasPermission(Permissions.AuditView)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PagedResult<AuditLogDto>>>> GetAuditLogs(
            [FromQuery] string? entity, [FromQuery] int? userId, [FromQuery] string? search,
            [FromQuery] DateTime? from, [FromQuery] DateTime? to,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default)
        {
            var result = await _audit.SearchAsync(entity, userId, search, from, to, page, pageSize, ct);
            return Ok(ApiResponse<PagedResult<AuditLogDto>>.SuccessResponse(result));
        }
    }
}
