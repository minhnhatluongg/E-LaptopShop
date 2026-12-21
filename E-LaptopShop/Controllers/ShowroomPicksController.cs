using E_LaptopShop.Application.Models;
using E_LaptopShop.Infra;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Controllers;

[ApiController]
[Route("api/v1/showroom-picks")]
public sealed class ShowroomPicksController(ApplicationDbContext db) : ControllerBase
{
    public sealed record Pick(string Brand, string Name, string Slug, decimal Price, decimal? Discount, string? ImageUrl);

    [HttpGet, AllowAnonymous]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<ApiResponse<List<Pick>>> Get(CancellationToken ct)
    {
        var until = DateTime.UtcNow;
        var from = until.AddDays(-30);
        var sales = db.OrderItems.AsNoTracking()
            .Where(i => i.Order.CreatedAt >= from && i.Order.CreatedAt < until
                && (i.Order.Status == "Completed" || i.Order.Status == "Delivered")
                && i.Quantity > 0 && i.Product.IsActive && i.Product.Brand != null && i.Product.Brand.IsActive
                && i.Product.Category != null && i.Product.Category.IsActive);

        // Rank brands by units, then take up to four different laptops from each brand.
        var brands = await sales.GroupBy(i => i.Product.BrandId)
            .OrderByDescending(g => g.Sum(i => i.Quantity)).ThenBy(g => g.Key)
            .Select(g => g.Key).Take(8).ToListAsync(ct);
        if (brands.Count == 0) return ApiResponse<List<Pick>>.SuccessResponse([]);

        var ranked = await sales.Where(i => brands.Contains(i.Product.BrandId))
            .GroupBy(i => new { i.Product.BrandId, i.ProductId })
            .Select(g => new { g.Key.BrandId, g.Key.ProductId, Units = g.Sum(i => i.Quantity) })
            .ToListAsync(ct);
        var ids = brands.SelectMany(brand => ranked.Where(p => p.BrandId == brand)
            .OrderByDescending(p => p.Units).ThenBy(p => p.ProductId).Take(4))
            .Select(p => p.ProductId).ToList();

        var products = await db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && p.IsActive && p.Brand != null && p.Brand.IsActive)
            .Select(p => new
            {
                p.Id, Brand = p.Brand!.Name, p.Name, p.Slug, p.Price, p.Discount,
                ImageUrl = p.ProductImages.OrderByDescending(i => i.IsMain).ThenBy(i => i.Id)
                    .Select(i => i.ImageUrl).FirstOrDefault()
            }).ToListAsync(ct);
        var picks = products.OrderBy(p => ids.IndexOf(p.Id))
            .Select(p => new Pick(p.Brand, p.Name, p.Slug, p.Price, p.Discount, p.ImageUrl)).ToList();
        return ApiResponse<List<Pick>>.SuccessResponse(picks);
    }
}
