using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.DeleteGift
{
    public class DeleteGiftCommand : IRequest<Unit> { public int Id { get; set; } }
}
