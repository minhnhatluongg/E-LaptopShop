using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.Products.Queries.GetAllProducts;

/// <summary>
/// Danh sách sản phẩm đa nhóm (giữ tham số và dạng phản hồi cũ, cộng thêm nhóm/thuộc tính/giá bán cuối).
/// Logic ở <see cref="ICatalogService.SearchProductsAsync"/>.
/// </summary>
public class GetAllProductsQueryHandler : IRequestHandler<GetAllProductsQuery, PagedResult<ProductDto>>
{
    private readonly ICatalogService _catalog;
    private readonly ILogger<GetAllProductsQueryHandler> _logger;

    public GetAllProductsQueryHandler(ICatalogService catalog, ILogger<GetAllProductsQueryHandler> logger)
    {
        _catalog = catalog;
        _logger = logger;
    }

    public Task<PagedResult<ProductDto>> Handle(GetAllProductsQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("GetAllProducts group={Group} category={CategoryId} search={Search} staff={Staff}",
            request.Group, request.CategoryId, request.Search, request.CallerIsStaff);

        return _catalog.SearchProductsAsync(new CatalogProductSearch
        {
            Group = request.Group,
            CategoryId = request.CategoryId,
            IncludeSubcategories = request.IncludeSubcategories,
            BrandId = request.BrandId,
            Search = request.Search,
            MinPrice = request.MinPrice,
            MaxPrice = request.MaxPrice,
            FinalPriceMin = request.FinalPriceMin,
            FinalPriceMax = request.FinalPriceMax,
            InStock = request.InStock,
            OnSale = request.OnSale,
            IsActive = request.IsActive,
            MinDiscount = request.MinDiscount,
            MaxDiscount = request.MaxDiscount,
            Attr = request.Attr ?? new List<string>(),
            SortBy = request.SortBy,
            IsAscending = request.IsAscending,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            CallerIsStaff = request.CallerIsStaff,
        }, cancellationToken);
    }
}
