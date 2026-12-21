using System.Security.Claims;
using E_LaptopShop.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Authorization;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly IPermissionService _permissions;

    public PermissionAuthorizationHandler(IPermissionService permissions) => _permissions = permissions;

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return;

        var raw = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (!int.TryParse(raw, out var userId))
            return;

        if (await _permissions.HasAnyPermissionAsync(userId, requirement.Permissions))
            context.Succeed(requirement);
    }
}

public static class ClaimsPrincipalPermissionExtensions
{
    public static int GetUserIdOrZero(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub"), out var id) ? id : 0;
}
