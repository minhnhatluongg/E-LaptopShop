using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface IEmailService
    {
        Task SendEmailVerificationAsync(string toEmail, string toName, string verificationToken, CancellationToken ct = default);
        Task SendWelcomeEmailAsync(string toEmail, string toName, CancellationToken ct = default);
        Task SendResendVerificationAsync(string toEmail, string toName, string verificationToken, CancellationToken ct = default);
    }
}
