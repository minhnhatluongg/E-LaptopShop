using System;
using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Commands.CreateBanner
{
    public record CreateBannerCommand : IRequest<BannerDto>
    {
        public string Title { get; init; } = string.Empty;
        public string? Subtitle { get; init; }
        public string ImageUrl { get; init; } = string.Empty;
        public string? LinkUrl { get; init; }
        public string Position { get; init; } = "HOMEPAGE_TOP";
        public int DisplayOrder { get; init; }
        public DateTime? StartsAt { get; init; }
        public DateTime? EndsAt { get; init; }
        public bool IsActive { get; init; } = true;
        public string? StyleConfig { get; init; }
    }
}
