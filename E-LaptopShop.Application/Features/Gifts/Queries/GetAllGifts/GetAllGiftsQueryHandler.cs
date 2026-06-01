using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetAllGifts
{
    public class GetAllGiftsQueryHandler : IRequestHandler<GetAllGiftsQuery, IEnumerable<GiftDto>>
    {
        private readonly IGiftService _svc;
        public GetAllGiftsQueryHandler(IGiftService svc) => _svc = svc;
        public Task<IEnumerable<GiftDto>> Handle(GetAllGiftsQuery req, CancellationToken ct)
            => _svc.GetAllAsync(req.ActiveOnly, ct);
    }
}
