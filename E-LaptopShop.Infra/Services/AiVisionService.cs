using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services
{
    /// <summary>
    /// AI Vision — gọi Anthropic Claude API để generate banner title/subtitle từ ảnh.
    /// Config: appsettings.json → "Anthropic:ApiKey", "Anthropic:Model" (mặc định claude-3-5-sonnet).
    /// Nếu chưa cấu hình API key → trả fallback rule-based.
    /// </summary>
    public class AiVisionService : IAiVisionService
    {
        private readonly HttpClient _http;
        private readonly IConfiguration _config;
        private readonly ILogger<AiVisionService> _logger;

        public AiVisionService(
            HttpClient http,
            IConfiguration config,
            ILogger<AiVisionService> logger)
        {
            _http = http;
            _config = config;
            _logger = logger;
        }

        public async Task<AiBannerSuggestion> SuggestBannerTextAsync(string imageUrl, CancellationToken ct = default)
        {
            var apiKey = _config["Anthropic:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogDebug("[AiVision] Chưa cấu hình Anthropic:ApiKey — dùng fallback");
                return Fallback(imageUrl);
            }

            try
            {
                var model = _config["Anthropic:Model"] ?? "claude-3-5-sonnet-20241022";

                // Build messages với ảnh URL
                var requestBody = new
                {
                    model,
                    max_tokens = 200,
                    messages = new[]
                    {
                        new
                        {
                            role = "user",
                            content = new object[]
                            {
                                new
                                {
                                    type = "image",
                                    source = new
                                    {
                                        type = "url",
                                        url = imageUrl,
                                    },
                                },
                                new
                                {
                                    type = "text",
                                    text = "Đây là banner cho website bán laptop. Hãy đề xuất 1 cặp Title (ngắn ≤60 ký tự) + Subtitle (≤100 ký tự) marketing tiếng Việt, hấp dẫn người mua. Trả về JSON đúng format: {\"title\":\"...\", \"subtitle\":\"...\"} — không thêm gì khác.",
                                },
                            },
                        },
                    },
                };

                using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
                req.Headers.Add("x-api-key", apiKey);
                req.Headers.Add("anthropic-version", "2023-06-01");
                req.Content = JsonContent.Create(requestBody);

                using var res = await _http.SendAsync(req, ct);
                if (!res.IsSuccessStatusCode)
                {
                    var err = await res.Content.ReadAsStringAsync(ct);
                    _logger.LogWarning("[AiVision] Anthropic API error {Code}: {Body}", res.StatusCode, err);
                    return Fallback(imageUrl);
                }

                using var stream = await res.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var text = doc.RootElement
                    .GetProperty("content")[0]
                    .GetProperty("text")
                    .GetString() ?? "";

                // Tìm JSON object trong text trả về
                var start = text.IndexOf('{');
                var end = text.LastIndexOf('}');
                if (start >= 0 && end > start)
                {
                    var json = text.Substring(start, end - start + 1);
                    try
                    {
                        using var parsed = JsonDocument.Parse(json);
                        var root = parsed.RootElement;
                        var title = root.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                        var subtitle = root.TryGetProperty("subtitle", out var s) ? s.GetString() ?? "" : "";
                        if (!string.IsNullOrWhiteSpace(title))
                        {
                            return new AiBannerSuggestion
                            {
                                Title = title.Trim(),
                                Subtitle = subtitle.Trim(),
                                Source = "claude",
                            };
                        }
                    }
                    catch (JsonException) { /* ignore, fallthrough */ }
                }

                _logger.LogWarning("[AiVision] Không parse được JSON từ response: {Text}", text);
                return Fallback(imageUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AiVision] Lỗi gọi Anthropic API");
                return Fallback(imageUrl);
            }
        }

        /// <summary>Fallback đơn giản — dùng tên file ảnh để gợi ý.</summary>
        private static AiBannerSuggestion Fallback(string imageUrl)
        {
            return new AiBannerSuggestion
            {
                Title = "🔥 Ưu đãi đặc biệt cho dòng Laptop mới nhất",
                Subtitle = "Giảm đến 35% — số lượng có hạn, săn ngay hôm nay!",
                Source = "fallback",
            };
        }
    }
}
