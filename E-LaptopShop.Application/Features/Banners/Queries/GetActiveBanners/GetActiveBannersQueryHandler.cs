using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.GetActiveBanners
{
    public class GetActiveBannersQueryHandler
        : IRequestHandler<GetActiveBannersQuery, IEnumerable<BannerDto>>
    {
        private readonly IBannerService _service;
        public GetActiveBannersQueryHandler(IBannerService s) { _service = s; }
        public Task<IEnumerable<BannerDto>> Handle(GetActiveBannersQuery r, CancellationToken ct)
            => _service.GetActiveByPositionAsync(r.Position, ct);
    }
}
