using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Commands.DeleteProductGift
{
    public class DeleteProductGiftCommandHandler
        : IRequestHandler<DeleteProductGiftCommand, int>
    {
        private readonly IProductGiftService _service;

        public DeleteProductGiftCommandHandler(IProductGiftService service)
        {
            _service = service;
        }

        public Task<int> Handle(DeleteProductGiftCommand request, CancellationToken ct)
            => _service.DeleteAsync(request.Id, ct);
    }
}
