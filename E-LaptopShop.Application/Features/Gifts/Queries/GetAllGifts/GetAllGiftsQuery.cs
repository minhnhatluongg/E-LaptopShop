using E_LaptopShop.Application.DTOs;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetAllGifts
{
    public class GetAllGiftsQuery : IRequest<IEnumerable<GiftDto>> { public bool ActiveOnly { get; set; } = false; }
}
