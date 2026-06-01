using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.CreateGift
{
    public class CreateGiftCommandHandler : IRequestHandler<CreateGiftCommand, GiftDto>
    {
        private readonly IGiftService _svc;
        public CreateGiftCommandHandler(IGiftService svc) => _svc = svc;
        public Task<GiftDto> Handle(CreateGiftCommand req, CancellationToken ct)
            => _svc.CreateAsync(new UpsertGiftDto
            {
                Name = req.Name, Description = req.Description,
                ThumbnailUrl = req.ThumbnailUrl, Stock = req.Stock, IsActive = req.IsActive,
            }, req.CreatedBy, ct);
    }
}
