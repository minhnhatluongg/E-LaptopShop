using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.GetBannerById
{
    public record GetBannerByIdQuery : IRequest<BannerDto?>
    {
        public int Id { get; init; }
    }
}
