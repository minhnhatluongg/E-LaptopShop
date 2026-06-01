using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.DeleteGift
{
    public class DeleteGiftCommandHandler : IRequestHandler<DeleteGiftCommand, Unit>
    {
        private readonly IGiftService _svc;
        public DeleteGiftCommandHandler(IGiftService svc) => _svc = svc;
        public async Task<Unit> Handle(DeleteGiftCommand req, CancellationToken ct)
        { await _svc.DeleteAsync(req.Id, ct); return Unit.Value; }
    }
}
