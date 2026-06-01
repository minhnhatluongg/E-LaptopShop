using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.UpdateGift
{
    public class UpdateGiftCommandHandler : IRequestHandler<UpdateGiftCommand, GiftDto>
    {
        private readonly IGiftService _svc;
        public UpdateGiftCommandHandler(IGiftService svc) => _svc = svc;
        public Task<GiftDto> Handle(UpdateGiftCommand req, CancellationToken ct)
            => _svc.UpdateAsync(req.Id, new UpsertGiftDto
            {
                Name = req.Name, Description = req.Description,
                ThumbnailUrl = req.ThumbnailUrl, Stock = req.Stock, IsActive = req.IsActive,
            }, ct);
    }
}
