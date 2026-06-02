using System.Collections.Generic;
using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.GetAllBanners
{
    public record GetAllBannersQuery : IRequest<IEnumerable<BannerDto>>;
}
