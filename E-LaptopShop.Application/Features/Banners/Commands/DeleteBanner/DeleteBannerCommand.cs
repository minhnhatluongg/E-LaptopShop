using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.DeleteBanner
{
    public record DeleteBannerCommand : IRequest<bool>
    {
        public int Id { get; init; }
    }
}
