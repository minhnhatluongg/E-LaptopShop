using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetProductGifts
{
    public class GetProductGiftsQueryHandler : IRequestHandler<GetProductGiftsQuery, IEnumerable<ProductGiftItemDto>>
    {
        private readonly IGiftService _svc;
        public GetProductGiftsQueryHandler(IGiftService svc) => _svc = svc;
        public Task<IEnumerable<ProductGiftItemDto>> Handle(GetProductGiftsQuery req, CancellationToken ct)
            => _svc.GetProductGiftsAsync(req.ProductId, ct);
    }
}
