using E_LaptopShop.Application.DTOs;
using MediatR;
namespace E_LaptopShop.Application.Features.Gifts.Commands.UpdateGift
{
    public class UpdateGiftCommand : IRequest<GiftDto>
    {
        public int     Id           { get; set; }
        public string  Name         { get; set; } = string.Empty;
        public string? Description  { get; set; }
        public string? ThumbnailUrl { get; set; }
        public int     Stock        { get; set; }
        public bool    IsActive     { get; set; } = true;
    }
}
