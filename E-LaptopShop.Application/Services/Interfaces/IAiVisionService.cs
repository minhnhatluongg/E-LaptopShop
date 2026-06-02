using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// AI Vision — gợi ý tiêu đề/mô tả từ ảnh.
    /// Implementation có thể là Anthropic Claude Vision, OpenAI GPT-4V, hoặc rule-based fallback.
    /// </summary>
    public interface IAiVisionService
    {
        /// <summary>
        /// Sinh tiêu đề + subtitle cho banner từ URL ảnh.
        /// Trả về fallback an toàn nếu provider lỗi.
        /// </summary>
        Task<AiBannerSuggestion> SuggestBannerTextAsync(string imageUrl, CancellationToken ct = default);
    }

    public record AiBannerSuggestion
    {
        public string Title { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public string Source { get; init; } = "fallback";
    }
}
