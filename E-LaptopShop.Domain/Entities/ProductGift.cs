using System;

namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Mapping N-N giữa sản phẩm CHÍNH và sản phẩm QUÀ TẶNG.
    /// Khi user mua sản phẩm chính, các gift được tự thêm vào OrderItems với UnitPrice = GiftPrice.
    /// GiftPrice = 0 → tặng miễn phí; > 0 → ưu đãi giảm giá khi mua kèm.
    /// </summary>
    public partial class ProductGift
    {
        public int Id { get; set; }
        public int ProductId { get; set; }      // SP chính
        public int GiftProductId { get; set; }  // SP làm quà
        public int Quantity { get; set; } = 1;
        public decimal GiftPrice { get; set; }  // 0 = miễn phí
        public string? Note { get; set; }       // VD: "Chuột Logitech MX 1 năm BH"
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? CreatedBy { get; set; }

        public virtual Product? Product { get; set; }
        public virtual Product? GiftProduct { get; set; }
    }
}
