using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.DeleteBanner
{
    public class DeleteBannerCommandHandler : IRequestHandler<DeleteBannerCommand, bool>
    {
        private readonly IBannerService _service;
        public DeleteBannerCommandHandler(IBannerService s) { _service = s; }
        public Task<bool> Handle(DeleteBannerCommand r, CancellationToken ct)
            => _service.DeleteAsync(r.Id, ct);
    }
}
