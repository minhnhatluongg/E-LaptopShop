using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using EmailSettingsModel = E_LaptopShop.Application.Models.EmailSettings;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;
using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Api.Controllers
{
    /// <summary>
    /// Endpoint kiểm tra gửi mail — dùng để xác nhận dịch vụ email hoạt động sau mỗi lần deploy.
    /// Bảo vệ bằng Admin/Manager để tránh bị lạm dụng làm relay spam trên production.
    /// </summary>
    [Route("api/v1/email-test")]
    public class EmailTestController : ApiV1ControllerBase
    {
        private readonly IEmailService _email;
        private readonly EmailSettingsModel _settings;
        private readonly ILogger<EmailTestController> _logger;

        public EmailTestController(
            IEmailService email,
            IOptions<EmailSettingsModel> settings,
            ILogger<EmailTestController> logger)
        {
            _email = email;
            _settings = settings.Value;
            _logger = logger;
        }

        public class EmailTestRequest
        {
            [Required(ErrorMessage = "Email là bắt buộc.")]
            [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
            public string Email { get; set; } = null!;
        }

        /// <summary>Xem cấu hình email đang áp dụng ở môi trường hiện tại (không lộ API key).</summary>
        [HttpGet("config")]
        [HasPermission(Permissions.SystemManage)]
        [Tags(ApiTags.Admin)]
        public IActionResult GetConfig()
        {
            return Ok(ApiResponse<object>.SuccessResponse(new
            {
                fromEmail = _settings.FromEmail,
                fromName = _settings.FromName,
                frontendUrl = _settings.FrontendUrl,
                apiKeyConfigured = !string.IsNullOrWhiteSpace(_settings.ApiKey),
                apiKeyPreview = MaskKey(_settings.ApiKey),
            }, "Cấu hình email đang áp dụng"));
        }

        /// <summary>Gửi 1 email mẫu tới địa chỉ bất kỳ. Trả về kết quả thật từ provider để biết gửi mail có hoạt động.</summary>
        [HttpPost]
        [HasPermission(Permissions.SystemManage)]
        [Tags(ApiTags.Admin)]
        [ProducesResponseType(typeof(ApiResponse<object>), 200)]
        [ProducesResponseType(typeof(ApiResponse<object>), 400)]
        public async Task<IActionResult> SendTest([FromBody] EmailTestRequest request, CancellationToken ct)
        {
            var email = request.Email?.Trim();
            if (string.IsNullOrWhiteSpace(email))
                return BadRequest(ApiResponse<object>.ErrorResponse("Email không hợp lệ."));

            // Báo sớm nếu thiếu cấu hình — nguyên nhân phổ biến nhất khiến mail không gửi sau deploy
            if (string.IsNullOrWhiteSpace(_settings.ApiKey))
                return Ok(ApiResponse<object>.ErrorResponse(
                    "EmailSettings:ApiKey chưa được cấu hình ở môi trường này. Email sẽ không gửi được. " +
                    "Hãy đặt EmailSettings trong appsettings.Production.json hoặc biến môi trường EmailSettings__ApiKey."));

            try
            {
                var providerResponse = await _email.SendTestEmailAsync(email, ct);
                _logger.LogInformation("[EmailTest] Sample email sent to {Email}", email);

                return Ok(ApiResponse<object>.SuccessResponse(new
                {
                    sentTo = email,
                    fromEmail = _settings.FromEmail,
                    providerResponse,
                }, $"Đã gửi email mẫu tới {email}. Vui lòng kiểm tra hộp thư (kể cả Spam)."));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[EmailTest] Failed to send sample email to {Email}", email);
                // Trả 200 + success=false kèm thông điệp thật để dễ chẩn đoán sau deploy
                return Ok(ApiResponse<object>.ErrorResponse($"Gửi email thất bại: {ex.Message}"));
            }
        }

        private static string MaskKey(string? key)
        {
            if (string.IsNullOrEmpty(key)) return "(trống)";
            return key.Length <= 8 ? "****" : $"{key[..6]}...{key[^2..]}";
        }
    }
}
