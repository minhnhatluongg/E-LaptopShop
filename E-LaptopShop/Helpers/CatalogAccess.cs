using System.Security.Claims;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Helpers
{
    /// <summary>Người gọi có được thấy sản phẩm ẩn / mọi nhóm không (quyền products.view). Khách vãng lai: không.</summary>
    public static class CatalogAccess
    {
        public static async Task<bool> CanViewHiddenProductsAsync(this ClaimsPrincipal? user, IPermissionService permissions, CancellationToken ct = default)
        {
            var raw = user?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(raw, out var userId) || userId <= 0) return false;
            return await permissions.HasAnyPermissionAsync(userId, new[] { Permissions.ProductsView }, ct);
        }
    }
}
