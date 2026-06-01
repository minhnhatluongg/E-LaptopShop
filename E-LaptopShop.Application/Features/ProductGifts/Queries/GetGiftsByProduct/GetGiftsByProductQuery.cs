using System.Collections.Generic;
using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Queries.GetGiftsByProduct
{
    public record GetGiftsByProductQuery : IRequest<IEnumerable<ProductGiftDto>>
    {
        public int ProductId { get; init; }
    }
}
