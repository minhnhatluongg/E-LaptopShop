using E_LaptopShop.Application.DTOs;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Queries.GetGiftById
{
    public class GetGiftByIdQuery : IRequest<GiftDto?> { public int Id { get; set; } }
}
