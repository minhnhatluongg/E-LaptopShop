using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetGiftStats
{
    public class GetGiftStatsQueryHandler : IRequestHandler<GetGiftStatsQuery, GiftStatsDto>
    {
        private readonly IGiftService _svc;
        public GetGiftStatsQueryHandler(IGiftService svc) => _svc = svc;
        public Task<GiftStatsDto> Handle(GetGiftStatsQuery req, CancellationToken ct)
            => _svc.GetStatsAsync(req.Year, ct);
    }
}
