using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.GetBannerById
{
    public class GetBannerByIdQueryHandler : IRequestHandler<GetBannerByIdQuery, BannerDto?>
    {
        private readonly IBannerService _service;
        public GetBannerByIdQueryHandler(IBannerService s) { _service = s; }
        public Task<BannerDto?> Handle(GetBannerByIdQuery r, CancellationToken ct)
            => _service.GetByIdAsync(r.Id, ct);
    }
}
