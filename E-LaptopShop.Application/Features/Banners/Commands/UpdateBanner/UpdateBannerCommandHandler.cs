using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.UpdateBanner
{
    public class UpdateBannerCommandHandler : IRequestHandler<UpdateBannerCommand, BannerDto?>
    {
        private readonly IBannerService _service;
        private readonly IMapper _mapper;
        public UpdateBannerCommandHandler(IBannerService s, IMapper m) { _service = s; _mapper = m; }

        public Task<BannerDto?> Handle(UpdateBannerCommand r, CancellationToken ct)
            => _service.UpdateAsync(r.Id, _mapper.Map<UpdateBannerDto>(r), ct);
    }
}
