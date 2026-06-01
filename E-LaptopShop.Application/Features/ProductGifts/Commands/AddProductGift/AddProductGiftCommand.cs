using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Commands.AddProductGift
{
    public record AddProductGiftCommand : IRequest<ProductGiftDto>
    {
        public int ProductId { get; init; }
        public int GiftProductId { get; init; }
        public int Quantity { get; init; } = 1;
        public decimal GiftPrice { get; init; } = 0m;
        public string? Note { get; init; }
        public bool IsActive { get; init; } = true;
        public string? CreatedBy { get; init; }
    }
}
