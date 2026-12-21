using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface IEmailService
    {
        Task SendEmailVerificationAsync(string toEmail, string toName, string verificationToken, CancellationToken ct = default);
        Task SendWelcomeEmailAsync(string toEmail, string toName, CancellationToken ct = default);
        Task SendResendVerificationAsync(string toEmail, string toName, string verificationToken, CancellationToken ct = default);

        /// <summary>Gửi email mẫu để kiểm tra cấu hình gửi mail (dùng sau mỗi lần deploy). Trả về body phản hồi của provider.</summary>
        Task<string> SendTestEmailAsync(string toEmail, CancellationToken ct = default);
    }
}
