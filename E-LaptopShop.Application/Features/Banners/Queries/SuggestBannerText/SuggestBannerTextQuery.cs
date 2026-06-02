using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.SuggestBannerText
{
    public record SuggestBannerTextQuery : IRequest<AiBannerSuggestion>
    {
        public string ImageUrl { get; init; } = string.Empty;
    }
}
