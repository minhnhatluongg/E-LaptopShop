using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Authorization;

public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(IReadOnlyList<string> permissions) => Permissions = permissions;

    /// <summary>Đạt nếu user có bất kỳ quyền nào trong danh sách.</summary>
    public IReadOnlyList<string> Permissions { get; }
}
