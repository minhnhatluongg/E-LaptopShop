using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.RemoveProductGift
{
    public class RemoveProductGiftCommandHandler : IRequestHandler<RemoveProductGiftCommand, Unit>
    {
        private readonly IGiftService _svc;
        public RemoveProductGiftCommandHandler(IGiftService svc) => _svc = svc;
        public async Task<Unit> Handle(RemoveProductGiftCommand req, CancellationToken ct)
        { await _svc.RemoveProductGiftAsync(req.Id, ct); return Unit.Value; }
    }
}
