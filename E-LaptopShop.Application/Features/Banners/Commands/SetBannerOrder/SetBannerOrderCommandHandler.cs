using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.SetBannerOrder
{
    public class SetBannerOrderCommandHandler : IRequestHandler<SetBannerOrderCommand, BannerDto?>
    {
        private readonly IBannerService _service;
        public SetBannerOrderCommandHandler(IBannerService s) { _service = s; }
        public Task<BannerDto?> Handle(SetBannerOrderCommand r, CancellationToken ct)
            => _service.SetOrderAsync(r.Id, r.Order, ct);
    }
}
