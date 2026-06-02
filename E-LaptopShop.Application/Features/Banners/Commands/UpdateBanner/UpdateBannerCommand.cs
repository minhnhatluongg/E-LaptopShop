using System;
using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.UpdateBanner
{
    public record UpdateBannerCommand : IRequest<BannerDto?>
    {
        public int Id { get; init; }
        public string? Title { get; init; }
        public string? Subtitle { get; init; }
        public string? ImageUrl { get; init; }
        public string? LinkUrl { get; init; }
        public string? Position { get; init; }
        public int? DisplayOrder { get; init; }
        public DateTime? StartsAt { get; init; }
        public DateTime? EndsAt { get; init; }
        public bool? IsActive { get; init; }
        public string? StyleConfig { get; init; }
    }
}
