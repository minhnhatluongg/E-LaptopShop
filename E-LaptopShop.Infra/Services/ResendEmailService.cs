using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Infra.Services
{
    /// <summary>
    /// Email service backed by Resend (https://resend.com).
    /// Free tier: 3,000 emails/month · 100/day.
    /// Set EmailSettings:ApiKey in appsettings.Development.json.
    /// </summary>
    public sealed class ResendEmailService : IEmailService
    {
        private readonly HttpClient _http;
        private readonly EmailSettings _settings;
        private readonly ILogger<ResendEmailService> _logger;

        public ResendEmailService(
            HttpClient http,
            IOptions<EmailSettings> settings,
            ILogger<ResendEmailService> logger)
        {
            _http     = http;
            _settings = settings.Value;
            _logger   = logger;
        }

        public async Task SendEmailVerificationAsync(
            string toEmail, string toName, string token, CancellationToken ct = default)
        {
            var link = $"{_settings.FrontendUrl.TrimEnd('/')}/auth/verify-email?token={token}";
            var html = VerificationEmailHtml(toName, link);
            await SendAsync(toEmail, $"[LaptopShop] Xác minh địa chỉ email của bạn", html, ct);
            _logger.LogInformation("[Email] Verification sent to {Email}", toEmail);
        }

        public async Task SendResendVerificationAsync(
            string toEmail, string toName, string token, CancellationToken ct = default)
        {
            var link = $"{_settings.FrontendUrl.TrimEnd('/')}/auth/verify-email?token={token}";
            var html = VerificationEmailHtml(toName, link, isResend: true);
            await SendAsync(toEmail, $"[LaptopShop] Gửi lại link xác minh email", html, ct);
            _logger.LogInformation("[Email] Re-verification sent to {Email}", toEmail);
        }

        public async Task SendWelcomeEmailAsync(
            string toEmail, string toName, CancellationToken ct = default)
        {
            var html = WelcomeEmailHtml(toName);
            await SendAsync(toEmail, "Chào mừng bạn đến với LaptopShop! 🎉", html, ct);
            _logger.LogInformation("[Email] Welcome email sent to {Email}", toEmail);
        }

        public async Task<string> SendTestEmailAsync(string toEmail, CancellationToken ct = default)
        {
            var body = await SendAsync(toEmail, "[LaptopShop] Email test - kiểm tra gửi mail", TestEmailHtml(), ct);
            _logger.LogInformation("[Email] Test email sent to {Email}", toEmail);
            return body;
        }

        // ── Private ───────────────────────────────────────────────────────────

        private async Task<string> SendAsync(string to, string subject, string html, CancellationToken ct)
        {
            var payload = new
            {
                from    = $"{_settings.FromName} <{_settings.FromEmail}>",
                to      = new[] { to },
                subject,
                html
            };

            var req = new HttpRequestMessage(System.Net.Http.HttpMethod.Post, "https://api.resend.com/emails")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);

            var res = await _http.SendAsync(req, ct);
            var body = await res.Content.ReadAsStringAsync(ct);

            if (!res.IsSuccessStatusCode)
            {
                _logger.LogError("[Email] Resend API error {Status}: {Body}", res.StatusCode, body);
                throw new System.Exception($"Email delivery failed ({res.StatusCode}): {body}");
            }
            return body;
        }

        // ── HTML templates ────────────────────────────────────────────────────

        private static string VerificationEmailHtml(string name, string link, bool isResend = false)
        {
            var badge   = isResend ? "Gửi lại xác minh" : "Xác minh tài khoản";
            var heading = isResend ? "Gửi lại link xác minh" : "Xác minh địa chỉ email của bạn";
            var subtext = isResend
                ? "Bạn vừa yêu cầu gửi lại link xác minh."
                : "Cảm ơn bạn đã đăng ký! Chỉ còn một bước nữa để hoàn tất tài khoản.";

            return $@"<!DOCTYPE html>
<html lang=""vi"">
<head>
  <meta charset=""UTF-8"">
  <meta name=""viewport"" content=""width=device-width,initial-scale=1.0"">
  <title>{heading}</title>
</head>
<body style=""margin:0;padding:0;background:#f3f4f6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;"">
<table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#f3f4f6;padding:48px 16px;"">
<tr><td align=""center"">

  <!-- Card -->
  <table width=""100%"" cellpadding=""0"" cellspacing=""0""
         style=""max-width:580px;background:#ffffff;border-radius:20px;overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,.07);"">

    <!-- ── Header gradient ── -->
    <tr>
      <td style=""background:linear-gradient(135deg,#4f46e5 0%,#7c3aed 100%);padding:40px 40px 32px;text-align:center;"">
        <!-- Logo -->
        <table cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto 20px;"">
          <tr>
            <td style=""background:rgba(255,255,255,.15);border-radius:12px;padding:10px 18px;"">
              <span style=""font-size:22px;font-weight:800;color:#fff;letter-spacing:-.5px;"">💻 LaptopShop</span>
            </td>
          </tr>
        </table>
        <!-- Badge -->
        <span style=""display:inline-block;background:rgba(255,255,255,.2);color:#fff;font-size:12px;font-weight:600;letter-spacing:.8px;text-transform:uppercase;padding:4px 14px;border-radius:99px;"">{badge}</span>
      </td>
    </tr>

    <!-- ── Body ── -->
    <tr>
      <td style=""padding:40px 40px 32px;"">

        <!-- Icon circle -->
        <table cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto 24px;"">
          <tr>
            <td style=""width:64px;height:64px;background:#eef2ff;border-radius:50%;text-align:center;vertical-align:middle;font-size:28px;"">
              ✉️
            </td>
          </tr>
        </table>

        <h1 style=""margin:0 0 10px;font-size:24px;font-weight:700;color:#111827;text-align:center;"">{heading}</h1>
        <p style=""margin:0 0 8px;font-size:15px;color:#6b7280;line-height:1.7;text-align:center;"">
          Xin chào <strong style=""color:#111827;"">{name}</strong>, {subtext}
        </p>
        <p style=""margin:0 0 32px;font-size:14px;color:#9ca3af;text-align:center;"">
          ⏱ Link có hiệu lực trong <strong style=""color:#4f46e5;"">24 giờ</strong>
        </p>

        <!-- CTA Button -->
        <table cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto 32px;"">
          <tr>
            <td style=""background:linear-gradient(135deg,#4f46e5,#7c3aed);border-radius:12px;"">
              <a href=""{link}""
                 style=""display:inline-block;padding:16px 40px;color:#fff;font-size:16px;font-weight:700;text-decoration:none;border-radius:12px;letter-spacing:-.2px;"">
                Xác minh email ngay →
              </a>
            </td>
          </tr>
        </table>

        <!-- Steps -->
        <table width=""100%"" cellpadding=""0"" cellspacing=""0""
               style=""background:#f9fafb;border-radius:12px;padding:20px 24px;margin-bottom:28px;"">
          <tr><td>
            <p style=""margin:0 0 12px;font-size:12px;font-weight:700;color:#6b7280;letter-spacing:.6px;text-transform:uppercase;"">Sau khi xác minh</p>
            <table cellpadding=""0"" cellspacing=""4"">
              <tr>
                <td style=""padding:4px 0;""><span style=""color:#4f46e5;font-weight:700;margin-right:8px;"">✓</span><span style=""font-size:14px;color:#374151;"">Đăng nhập tự động</span></td>
              </tr>
              <tr>
                <td style=""padding:4px 0;""><span style=""color:#4f46e5;font-weight:700;margin-right:8px;"">✓</span><span style=""font-size:14px;color:#374151;"">Nhận coupon WELCOME10 (-10%)</span></td>
              </tr>
              <tr>
                <td style=""padding:4px 0;""><span style=""color:#4f46e5;font-weight:700;margin-right:8px;"">✓</span><span style=""font-size:14px;color:#374151;"">Bắt đầu tích điểm thành viên</span></td>
              </tr>
            </table>
          </td></tr>
        </table>

        <!-- Fallback link -->
        <p style=""margin:0;font-size:12px;color:#9ca3af;text-align:center;line-height:1.6;"">
          Nút không hoạt động? Dán link vào trình duyệt:<br>
          <a href=""{link}"" style=""color:#4f46e5;word-break:break-all;font-size:11px;"">{link}</a>
        </p>

      </td>
    </tr>

    <!-- ── Divider ── -->
    <tr>
      <td style=""padding:0 40px;"">
        <hr style=""border:none;border-top:1px solid #f3f4f6;margin:0;"">
      </td>
    </tr>

    <!-- ── Footer ── -->
    <tr>
      <td style=""padding:20px 40px;text-align:center;"">
        <p style=""margin:0 0 6px;font-size:12px;color:#9ca3af;"">
          Nếu bạn không đăng ký tài khoản tại LaptopShop, hãy bỏ qua email này.
        </p>
        <p style=""margin:0;font-size:12px;color:#d1d5db;"">
          © 2025 LaptopShop &nbsp;·&nbsp;
          <a href=""mailto:cusocisme@gmail.com"" style=""color:#9ca3af;text-decoration:none;"">cusocisme@gmail.com</a>
        </p>
      </td>
    </tr>

  </table>
</td></tr>
</table>
</body>
</html>";
        }

        private static string TestEmailHtml() => @"<!DOCTYPE html>
<html lang=""vi""><head><meta charset=""UTF-8""></head>
<body style=""margin:0;background:#f3f4f6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;padding:40px 16px;"">
  <table width=""100%"" cellpadding=""0"" cellspacing=""0""><tr><td align=""center"">
    <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""max-width:520px;background:#fff;border-radius:16px;overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,.06);"">
      <tr><td style=""background:linear-gradient(135deg,#465fff,#3641f5);padding:28px 32px;"">
        <span style=""font-size:18px;font-weight:800;color:#fff;letter-spacing:-.3px;"">LaptopShop</span>
        <span style=""display:block;margin-top:4px;font-size:12px;color:rgba(255,255,255,.8);text-transform:uppercase;letter-spacing:.8px;"">Email test</span>
      </td></tr>
      <tr><td style=""padding:32px;"">
        <h1 style=""margin:0 0 10px;font-size:20px;color:#111827;"">Hệ thống gửi mail hoạt động</h1>
        <p style=""margin:0 0 8px;font-size:14px;line-height:1.7;color:#374151;"">
          Nếu bạn nhận được email này, dịch vụ gửi mail (Resend) đang hoạt động bình thường sau khi deploy.
        </p>
        <p style=""margin:0;font-size:12px;color:#9ca3af;"">Đây là email kiểm tra tự động, vui lòng bỏ qua.</p>
      </td></tr>
    </table>
  </td></tr></table>
</body></html>";

        private static string WelcomeEmailHtml(string name) => $@"<!DOCTYPE html>
<html lang=""vi"">
<head>
  <meta charset=""UTF-8"">
  <meta name=""viewport"" content=""width=device-width,initial-scale=1.0"">
  <title>Chào mừng đến với LaptopShop!</title>
</head>
<body style=""margin:0;padding:0;background:#f3f4f6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;"">
<table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#f3f4f6;padding:48px 16px;"">
<tr><td align=""center"">
  <table width=""100%"" cellpadding=""0"" cellspacing=""0""
         style=""max-width:580px;background:#fff;border-radius:20px;overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,.07);"">

    <tr>
      <td style=""background:linear-gradient(135deg,#059669 0%,#0891b2 100%);padding:40px;text-align:center;"">
        <table cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto 16px;"">
          <tr>
            <td style=""background:rgba(255,255,255,.15);border-radius:12px;padding:10px 18px;"">
              <span style=""font-size:22px;font-weight:800;color:#fff;"">💻 LaptopShop</span>
            </td>
          </tr>
        </table>
        <div style=""font-size:48px;margin:8px 0;"">🎉</div>
        <h1 style=""margin:8px 0 0;font-size:26px;font-weight:800;color:#fff;"">Chào mừng, {name}!</h1>
      </td>
    </tr>

    <tr>
      <td style=""padding:40px;"">
        <p style=""margin:0 0 24px;font-size:16px;color:#374151;line-height:1.7;text-align:center;"">
          Tài khoản của bạn đã được xác minh thành công. Khám phá ngay!
        </p>

        <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""border-radius:12px;overflow:hidden;margin-bottom:28px;"">
          <tr style=""background:#f0fdf4;"">
            <td style=""padding:16px 20px;border-bottom:1px solid #d1fae5;"">
              <span style=""font-size:20px;margin-right:12px;"">🎁</span>
              <span style=""font-size:14px;font-weight:600;color:#065f46;"">Coupon WELCOME10 — Giảm 10% đơn đầu tiên</span>
            </td>
          </tr>
          <tr style=""background:#eff6ff;"">
            <td style=""padding:16px 20px;border-bottom:1px solid #dbeafe;"">
              <span style=""font-size:20px;margin-right:12px;"">⭐</span>
              <span style=""font-size:14px;font-weight:600;color:#1e40af;"">Tích điểm thành viên mỗi đơn hàng</span>
            </td>
          </tr>
          <tr style=""background:#faf5ff;"">
            <td style=""padding:16px 20px;"">
              <span style=""font-size:20px;margin-right:12px;"">📦</span>
              <span style=""font-size:14px;font-weight:600;color:#6b21a8;"">Theo dõi đơn hàng & bảo hành dễ dàng</span>
            </td>
          </tr>
        </table>

        <table cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto;"">
          <tr>
            <td style=""background:linear-gradient(135deg,#059669,#0891b2);border-radius:12px;"">
              <a href=""https://be-shopminhnhat.click/products""
                 style=""display:inline-block;padding:14px 36px;color:#fff;font-size:15px;font-weight:700;text-decoration:none;border-radius:12px;"">
                Khám phá sản phẩm →
              </a>
            </td>
          </tr>
        </table>

        <p style=""margin:28px 0 0;font-size:12px;color:#9ca3af;text-align:center;"">
          © 2025 LaptopShop &nbsp;·&nbsp;
          <a href=""mailto:cusocisme@gmail.com"" style=""color:#9ca3af;text-decoration:none;"">cusocisme@gmail.com</a>
        </p>
      </td>
    </tr>
  </table>
</td></tr>
</table>
</body>
</html>";
    }
}
