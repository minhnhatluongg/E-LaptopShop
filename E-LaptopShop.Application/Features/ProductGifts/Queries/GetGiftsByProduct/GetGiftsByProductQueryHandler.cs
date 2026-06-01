using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Queries.GetGiftsByProduct
{
    public class GetGiftsByProductQueryHandler
        : IRequestHandler<GetGiftsByProductQuery, IEnumerable<ProductGiftDto>>
    {
        private readonly IProductGiftService _service;

        public GetGiftsByProductQueryHandler(IProductGiftService service)
        {
            _service = service;
        }

        public Task<IEnumerable<ProductGiftDto>> Handle(
            GetGiftsByProductQuery request, CancellationToken ct)
            => _service.GetByProductIdAsync(request.ProductId, ct);
    }
}
