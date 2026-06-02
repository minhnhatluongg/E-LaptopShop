using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.SetBannerOrder
{
    public record SetBannerOrderCommand : IRequest<BannerDto?>
    {
        public int Id { get; init; }
        public int Order { get; init; }
    }
}
