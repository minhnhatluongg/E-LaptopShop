namespace E_LaptopShop.Application.DTOs.Auth
{
    public class RegisterResponseDto
    {
        public string Email { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public bool RequiresEmailVerification { get; set; } = true;
    }
}
