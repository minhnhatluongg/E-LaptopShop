using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.Banners.Queries.SuggestBannerText
{
    public class SuggestBannerTextQueryHandler
        : IRequestHandler<SuggestBannerTextQuery, AiBannerSuggestion>
    {
        private readonly IAiVisionService _ai;
        public SuggestBannerTextQueryHandler(IAiVisionService ai) { _ai = ai; }

        public Task<AiBannerSuggestion> Handle(SuggestBannerTextQuery request, CancellationToken ct)
            => _ai.SuggestBannerTextAsync(request.ImageUrl, ct);
    }
}
