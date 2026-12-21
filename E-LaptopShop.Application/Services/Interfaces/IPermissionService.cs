using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// Phân quyền theo vai trò, lưu ở bảng RolePermissions. Kết quả được cache trong bộ nhớ
    /// và xóa cache ngay khi đổi quyền/đổi vai trò, nên thay đổi có hiệu lực ở request kế tiếp (không cần đăng nhập lại).
    /// </summary>
    public interface IPermissionService
    {
        /// <summary>Tập quyền hiệu lực của user (rỗng nếu tài khoản bị khóa hoặc là khách).</summary>
        Task<IReadOnlySet<string>> GetUserPermissionsAsync(int userId, CancellationToken ct = default);

        Task<bool> HasAnyPermissionAsync(int userId, IEnumerable<string> permissions, CancellationToken ct = default);

        Task<MyPermissionsDto> GetMyPermissionsAsync(int userId, CancellationToken ct = default);

        IReadOnlyList<PermissionGroup> GetCatalog();

        Task<List<RolePermissionsDto>> GetMatrixAsync(CancellationToken ct = default);

        /// <summary>Thay toàn bộ quyền của một vai trò. Chặn: sửa Super Admin, tự sửa vai trò của mình, cấp quyền mình không có.</summary>
        Task<RolePermissionsDto> UpdateRolePermissionsAsync(int actorUserId, int roleId, IEnumerable<string> permissions, CancellationToken ct = default);

        /// <summary>
        /// Kiểm tra actor có được tạo/sửa/khóa/xóa tài khoản targetUserId và gán newRoleId không. Ném ForbiddenException nếu không.
        /// changesAccess = đổi vai trò, khóa/mở, xóa (không cho tự làm với chính mình).
        /// </summary>
        Task EnsureCanManageUserAsync(int actorUserId, int? targetUserId, int? newRoleId, bool changesAccess, CancellationToken ct = default);

        /// <summary>Gọi sau khi đổi vai trò/trạng thái của user.</summary>
        void InvalidateUser(int userId);

        /// <summary>Nạp quyền mặc định cho các vai trò nếu bảng RolePermissions còn trống (chạy lúc khởi động).</summary>
        Task EnsureDefaultsAsync(CancellationToken ct = default);
    }

    public interface IAuditLogger
    {
        /// <summary>Thêm một dòng nhật ký vào DbContext hiện tại (lưu cùng SaveChanges của thao tác chính).</summary>
        void Add(string entityName, string? entityId, string action, object? oldValues = null, object? newValues = null, int? userId = null);

        /// <summary>Thêm và lưu ngay (dùng khi thao tác chính đã được lưu ở nơi khác, ví dụ trong MediatR handler).</summary>
        Task LogAsync(string entityName, string? entityId, string action, object? oldValues = null, object? newValues = null, CancellationToken ct = default);

        Task<E_LaptopShop.Application.Common.Pagination.PagedResult<AuditLogDto>> SearchAsync(
            string? entityName, int? userId, string? search, System.DateTime? from, System.DateTime? to,
            int page, int pageSize, CancellationToken ct = default);
    }
}
