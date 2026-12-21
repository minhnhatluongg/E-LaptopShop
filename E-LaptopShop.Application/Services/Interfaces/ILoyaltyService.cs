using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// Logic Loyalty:
    /// - Khi đơn chuyển Delivered/Completed: cộng điểm theo công thức và LifetimeSpend.
    /// - Re-evaluate tier dựa trên LifetimeSpend (Đồng→Bạc→Vàng→Bạch Kim).
    /// - Nếu là đơn đầu tiên thành công → cấp coupon WELCOME10.
    ///
    /// Quy đổi điểm: 1.000đ → 1 điểm × PointsMultiplier của tier hiện tại.
    /// </summary>
    public interface ILoyaltyService
    {
        /// <summary>
        /// Award điểm + cập nhật tier cho user dựa trên 1 order vừa Delivered/Completed.
        /// Idempotent: kiểm tra PointTransaction theo OrderId, đã có thì bỏ qua.
        /// </summary>
        Task AwardForDeliveredOrderAsync(int orderId, CancellationToken ct = default);

        /// <summary>
        /// Phần trăm giảm giá hiện tại của user theo tier (0..100).
        /// Trả 0 nếu user chưa có UserLoyalty hoặc tier không active.
        /// </summary>
        Task<decimal> GetTierDiscountPercentAsync(int userId, CancellationToken ct = default);

        /// <summary>Hạng thành viên hiện tại của user (mặc định hạng thấp nhất nếu chưa có UserLoyalty).</summary>
        Task<DTOs.MyLoyaltyDto> GetMyLoyaltyAsync(int userId, CancellationToken ct = default);
    }
}
