namespace E_LaptopShop.Infra.Services
{
    /// <summary>
    /// Mốc ngày theo giờ Việt Nam (UTC+7) cho dữ liệu lưu UTC.
    /// Bộ lọc "từ ngày / đến ngày" trên trang admin gửi ngày lịch (yyyy-MM-dd) theo giờ VN.
    /// </summary>
    internal static class VnTime
    {
        public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

        /// <summary>Đầu ngày VN (00:00 +07) quy ra UTC.</summary>
        public static DateTime DayStartUtc(DateTime vnDate) => vnDate.Date - Offset;

        /// <summary>Đầu ngày VN kế tiếp quy ra UTC: dùng làm cận trên (không gồm) cho "đến ngày".</summary>
        public static DateTime NextDayStartUtc(DateTime vnDate) => vnDate.Date.AddDays(1) - Offset;

        /// <summary>Ngày hôm nay theo giờ VN.</summary>
        public static DateTime TodayVn(DateTime utcNow) => (utcNow + Offset).Date;
    }
}
