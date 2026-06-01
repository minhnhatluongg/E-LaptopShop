using E_LaptopShop.Application.DTOs;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetGiftStats
{
    public class GetGiftStatsQuery : IRequest<GiftStatsDto> { public int Year { get; set; } }
}
