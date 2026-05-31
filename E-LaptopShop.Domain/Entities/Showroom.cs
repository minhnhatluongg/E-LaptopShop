namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Thông tin showroom / chi nhánh — hiển thị trang Liên hệ + bản đồ.
    /// </summary>
    public class Showroom
    {
        public int     Id           { get; set; }
        public string  Name         { get; set; } = null!;   // "Chi nhánh Quận 1"
        public string  Address      { get; set; } = null!;   // Địa chỉ đầy đủ
        public string? Phone        { get; set; }
        public string? Email        { get; set; }
        public string? OpeningHours { get; set; }            // "T2–CN: 8:00 – 22:00"
        /// <summary>
        /// Google Maps embed URL — lấy từ Google Maps → Chia sẻ → Nhúng bản đồ.
        /// Nếu để trống, tự sinh URL tra cứu theo địa chỉ.
        /// </summary>
        public string? MapEmbedUrl  { get; set; }
        public bool    IsActive     { get; set; } = true;
        public int     DisplayOrder { get; set; } = 0;
        /// <summary>Open | Closed | Maintenance</summary>
        public string  Status       { get; set; } = "Open";
        public DateTime CreatedAt   { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt  { get; set; }
    }
}
