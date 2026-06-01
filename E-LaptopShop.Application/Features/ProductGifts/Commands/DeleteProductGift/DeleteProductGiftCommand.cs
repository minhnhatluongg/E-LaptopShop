using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Commands.DeleteProductGift
{
    public record DeleteProductGiftCommand : IRequest<int>
    {
        public int Id { get; init; }
    }
}
