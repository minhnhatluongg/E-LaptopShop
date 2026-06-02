using System.Collections.Generic;
using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.GetActiveBanners
{
    public record GetActiveBannersQuery : IRequest<IEnumerable<BannerDto>>
    {
        public string Position { get; init; } = "HOMEPAGE_TOP";
    }
}
