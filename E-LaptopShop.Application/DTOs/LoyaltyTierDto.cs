namespace E_LaptopShop.Application.DTOs
{
    public class LoyaltyTierDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal MinSpend { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal PointsMultiplier { get; set; }
        public bool IsActive { get; set; }
    }

    public class UpdateLoyaltyTierDto
    {
        public string? Name { get; set; }
        public decimal? MinSpend { get; set; }
        public decimal? DiscountPercent { get; set; }
        public decimal? PointsMultiplier { get; set; }
        public bool? IsActive { get; set; }
    }
}
