namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Phiếu bảo hành — sinh tự động khi đơn hàng chuyển sang Delivered.
    /// Một OrderItem = một WarrantyCertificate.
    /// </summary>
    public class WarrantyCertificate
    {
        public int     Id             { get; set; }

        /// <summary>Mã phiếu bảo hành — format WR-{yyyy}-{6 digits}</summary>
        public string  WarrantyCode   { get; set; } = null!;

        public int     OrderId        { get; set; }
        public int     OrderItemId    { get; set; }
        public int     ProductId      { get; set; }
        public int?    UserId         { get; set; }

        /// <summary>Số serial máy — nhập khi soạn đơn hoặc khi giao hàng.</summary>
        public string? SerialNumber   { get; set; }

        public string  ProductName    { get; set; } = null!;

        public DateTime PurchaseDate  { get; set; }
        public int     WarrantyMonths { get; set; } = 24;
        public DateTime StartDate     { get; set; }
        public DateTime EndDate       { get; set; }

        /// <summary>Active | Expired | Voided</summary>
        public string  Status         { get; set; } = "Active";

        public string? Notes          { get; set; }
        public DateTime CreatedAt     { get; set; } = DateTime.UtcNow;

        // Navigation
        public virtual Order?     Order     { get; set; }
        public virtual OrderItem? OrderItem { get; set; }
        public virtual Product?   Product   { get; set; }
        public virtual User?      User      { get; set; }
    }
}
