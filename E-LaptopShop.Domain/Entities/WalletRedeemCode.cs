using System;

namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Mã quà tặng nạp ví — admin generate, user nhập code để cộng tiền.
    /// 1 code = 1 lần dùng (UsedByUserId != null → đã dùng).
    /// POCO entity — see Infra/Data/Configurations/WalletRedeemCodeConfiguration.cs.
    /// </summary>
    public partial class WalletRedeemCode
    {
        public int Id { get; set; }
        public string Code { get; set; } = null!;
        public decimal Amount { get; set; }
        public string? Note { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? CreatedBy { get; set; }
        public DateTime? ExpiresAt { get; set; }

        public int? UsedByUserId { get; set; }
        public DateTime? UsedAt { get; set; }

        public virtual User? UsedByUser { get; set; }
    }
}
