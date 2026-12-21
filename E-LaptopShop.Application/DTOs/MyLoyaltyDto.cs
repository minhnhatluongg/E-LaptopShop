namespace E_LaptopShop.Application.DTOs
{
    /// <summary>Thông tin hạng thành viên của user hiện tại (để hiển thị ví theo hạng).</summary>
    public class MyLoyaltyDto
    {
        public int TierId { get; set; }
        public string TierName { get; set; } = "Đồng";
        public int TotalPoints { get; set; }
        public decimal LifetimeSpend { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal PointsMultiplier { get; set; }

        // Tiến độ lên hạng kế tiếp (null nếu đã ở hạng cao nhất)
        public string? NextTierName { get; set; }
        public decimal? NextTierMinSpend { get; set; }
        public decimal? AmountToNextTier { get; set; }
    }
}
