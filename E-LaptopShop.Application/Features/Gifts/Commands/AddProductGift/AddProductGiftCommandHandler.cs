using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.AddProductGift
{
    public class AddProductGiftCommandHandler : IRequestHandler<AddProductGiftCommand, Unit>
    {
        private readonly IGiftService _svc;
        public AddProductGiftCommandHandler(IGiftService svc) => _svc = svc;
        public async Task<Unit> Handle(AddProductGiftCommand req, CancellationToken ct)
        { await _svc.AddProductGiftAsync(req.ProductId, req.GiftId, req.Quantity, req.GiftPrice, req.Note, ct); return Unit.Value; }
    }
}
