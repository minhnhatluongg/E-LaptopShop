using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.GetAllBanners
{
    public class GetAllBannersQueryHandler
        : IRequestHandler<GetAllBannersQuery, IEnumerable<BannerDto>>
    {
        private readonly IBannerService _service;
        public GetAllBannersQueryHandler(IBannerService s) { _service = s; }
        public Task<IEnumerable<BannerDto>> Handle(GetAllBannersQuery r, CancellationToken ct)
            => _service.GetAllAsync(ct);
    }
}
