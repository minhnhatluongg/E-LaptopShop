using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetGiftById
{
    public class GetGiftByIdQueryHandler : IRequestHandler<GetGiftByIdQuery, GiftDto?>
    {
        private readonly IGiftService _svc;
        public GetGiftByIdQueryHandler(IGiftService svc) => _svc = svc;
        public Task<GiftDto?> Handle(GetGiftByIdQuery req, CancellationToken ct)
            => _svc.GetByIdAsync(req.Id, ct);
    }
}
