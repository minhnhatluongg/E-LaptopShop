using System.Globalization;
using System.Text;

namespace E_LaptopShop.Application.Common.Catalog
{
    /// <summary>
    /// Quy tắc giá duy nhất của cửa hàng (xem docs/09_MULTI_GROUP_CATALOG_DESIGN.md mục 1).
    /// - Sản phẩm không biến thể: giá niêm yết = Products.Price, giá cuối = Price × (1 − Discount/100) làm tròn đồng.
    /// - Biến thể: giá cuối = ProductVariants.Price, giá niêm yết = CompareAtPrice (nếu lớn hơn). Không áp thêm Products.Discount.
    /// </summary>
    public static class CatalogPricing
    {
        public static decimal RoundVnd(decimal value) => Math.Round(value, 0, MidpointRounding.AwayFromZero);

        public static decimal ProductFinalPrice(decimal listPrice, decimal? discountPercent) =>
            discountPercent is > 0 and <= 100 ? RoundVnd(listPrice * (1m - discountPercent.Value / 100m)) : listPrice;

        public static decimal VariantListPrice(decimal price, decimal? compareAtPrice) =>
            compareAtPrice is { } c && c > price ? c : price;

        /// <summary>Phần trăm giảm đầy đủ độ chính xác: list × (1 − p/100) = final (cho màn cũ tự tính giá từ discount).</summary>
        public static decimal ExactDiscountPercent(decimal listPrice, decimal finalPrice) =>
            listPrice > 0 && finalPrice < listPrice ? (1m - finalPrice / listPrice) * 100m : 0m;

        /// <summary>Phần trăm giảm để hiển thị (làm tròn số nguyên) — không dùng để tính tiền.</summary>
        public static int DisplayDiscountPercent(decimal listPrice, decimal finalPrice) =>
            listPrice > 0 && finalPrice < listPrice
                ? (int)Math.Round((1m - finalPrice / listPrice) * 100m, MidpointRounding.AwayFromZero)
                : 0;
    }

    /// <summary>Chuẩn hóa tiếng Việt để tìm kiếm có/không dấu: chữ thường, bỏ dấu, đ → d, gộp khoảng trắng.</summary>
    public static class VietnameseText
    {
        public static string Fold(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var s = text.Trim().ToLowerInvariant().Replace('đ', 'd').Replace('Đ', 'd');
            var decomposed = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            var lastSpace = false;
            foreach (var ch in decomposed)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsWhiteSpace(ch))
                {
                    if (!lastSpace) sb.Append(' ');
                    lastSpace = true;
                    continue;
                }
                sb.Append(ch);
                lastSpace = false;
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
        }
    }
}
