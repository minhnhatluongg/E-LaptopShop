using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.AddProductGift
{
    public class AddProductGiftCommand : IRequest<Unit>
    {
        public int     ProductId { get; set; }
        public int     GiftId    { get; set; }
        public int     Quantity  { get; set; } = 1;
        public decimal GiftPrice { get; set; } = 0;
        public string? Note      { get; set; }
    }
}
