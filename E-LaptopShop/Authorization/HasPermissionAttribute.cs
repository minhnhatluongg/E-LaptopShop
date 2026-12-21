using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Authorization;

/// <summary>
/// Yêu cầu người gọi có ÍT NHẤT MỘT trong các quyền đã liệt kê (xem E_LaptopShop.Domain.Constants.Permissions).
/// Quyền được tra trong DB (bảng RolePermissions, có cache) theo vai trò hiện tại của user,
/// nên đổi quyền trên trang "Phân quyền" có hiệu lực ngay mà không cần đăng nhập lại.
/// </summary>
/// <example>[HasPermission(Permissions.OrdersManage, Permissions.OrdersFulfill)]</example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "PERM:";

    public HasPermissionAttribute(params string[] permissions)
    {
        if (permissions == null || permissions.Length == 0)
            throw new ArgumentException("Cần ít nhất một quyền.", nameof(permissions));
        Permissions = permissions;
        Policy = PolicyPrefix + string.Join(",", permissions);
    }

    public IReadOnlyList<string> Permissions { get; }
}
