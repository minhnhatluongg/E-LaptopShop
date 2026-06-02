using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.CreateBanner
{
    public class CreateBannerCommandHandler : IRequestHandler<CreateBannerCommand, BannerDto>
    {
        private readonly IBannerService _service;
        private readonly IMapper _mapper;
        public CreateBannerCommandHandler(IBannerService s, IMapper m) { _service = s; _mapper = m; }

        public Task<BannerDto> Handle(CreateBannerCommand r, CancellationToken ct)
            => _service.CreateAsync(_mapper.Map<CreateBannerDto>(r), ct);
    }
}
