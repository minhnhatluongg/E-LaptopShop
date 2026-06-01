using E_LaptopShop.Application.DTOs;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.CreateGift
{
    public class CreateGiftCommand : IRequest<GiftDto>
    {
        public string  Name         { get; set; } = string.Empty;
        public string? Description  { get; set; }
        public string? ThumbnailUrl { get; set; }
        public int     Stock        { get; set; } = 0;
        public bool    IsActive     { get; set; } = true;
        public string  CreatedBy    { get; set; } = string.Empty;
    }
}
