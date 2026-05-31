using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface IWarrantyService
    {
        /// <summary>
        /// Sinh phiếu bảo hành cho tất cả OrderItems của một đơn hàng.
        /// Idempotent — gọi nhiều lần cùng orderId chỉ tạo 1 lần mỗi item.
        /// </summary>
        Task GenerateForOrderAsync(int orderId, CancellationToken ct = default);

        /// <summary>
        /// Tra cứu bằng WarrantyCode hoặc SerialNumber (tự động nhận dạng).
        /// WarrantyCode bắt đầu bằng "WR-", còn lại coi là SerialNumber.
        /// </summary>
        Task<WarrantyDto?> LookupAsync(string query, CancellationToken ct = default);

        /// <summary>
        /// Lấy tất cả phiếu bảo hành của một user (trang tài khoản).
        /// </summary>
        Task<IEnumerable<WarrantyDto>> GetByUserIdAsync(int userId, CancellationToken ct = default);

        /// <summary>
        /// Lấy phiếu bảo hành theo orderId (admin / detail đơn hàng).
        /// </summary>
        Task<IEnumerable<WarrantyDto>> GetByOrderIdAsync(int orderId, CancellationToken ct = default);
    }
}
