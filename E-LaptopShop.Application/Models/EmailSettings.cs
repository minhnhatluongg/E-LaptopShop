namespace E_LaptopShop.Application.Models
{
    public class EmailSettings
    {
        public string ApiKey { get; set; } = string.Empty;
        public string FromEmail { get; set; } = "onboarding@resend.dev";
        public string FromName { get; set; } = "LaptopShop";
        public string FrontendUrl { get; set; } = "http://localhost:5173";
        public int VerificationTokenExpiryHours { get; set; } = 24;
    }
}
