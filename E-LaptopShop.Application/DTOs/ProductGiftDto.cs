namespace E_LaptopShop.Application.DTOs
{
    /// <summary>Gift item gắn vào 1 product chính — hiển thị trên trang detail.</summary>
    public class ProductGiftDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int GiftProductId { get; set; }
        public string GiftProductName { get; set; } = string.Empty;
        public string? GiftProductSlug { get; set; }
        public string? GiftImageUrl { get; set; }
        public decimal GiftOriginalPrice { get; set; }
        public int Quantity { get; set; }
        public decimal GiftPrice { get; set; }
        public string? Note { get; set; }
        public bool IsActive { get; set; }

        /// <summary>Số tiền "đã tiết kiệm" so với mua riêng (GiftOriginalPrice - GiftPrice) × Quantity.</summary>
        public decimal SavingAmount => (GiftOriginalPrice - GiftPrice) * Quantity;
    }

    public class AddProductGiftDto
    {
        public int ProductId { get; set; }
        public int GiftProductId { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal GiftPrice { get; set; } = 0;
        public string? Note { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
