using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.RemoveProductGift
{
    public class RemoveProductGiftCommand : IRequest<Unit> { public int Id { get; set; } }
}
