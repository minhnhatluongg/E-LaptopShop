using E_LaptopShop.Application.DTOs;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetProductGifts
{
    public class GetProductGiftsQuery : IRequest<IEnumerable<ProductGiftItemDto>> { public int ProductId { get; set; } }
}
