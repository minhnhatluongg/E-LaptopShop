using E_LaptopShop.Application.Common.Catalog;
using Xunit;

namespace E_LaptopShop.Tests;

/// <summary>Quy tắc giá và chuẩn hóa tìm kiếm — không cần database.</summary>
public class PricingTests
{
    [Theory]
    [InlineData(20_000_000, 10, 18_000_000)]
    [InlineData(1_590_000, 0, 1_590_000)]
    [InlineData(999_999, 12.5, 874_999)]      // 874999.125 → làm tròn đồng
    [InlineData(1_000_001, 50, 500_001)]      // 500000.5 → AwayFromZero (không phải banker's)
    public void ProductFinalPrice_RoundsToDong_AwayFromZero(decimal list, decimal discount, decimal expected) =>
        Assert.Equal(expected, CatalogPricing.ProductFinalPrice(list, discount));

    [Fact]
    public void ProductFinalPrice_IgnoresInvalidDiscount()
    {
        Assert.Equal(1000m, CatalogPricing.ProductFinalPrice(1000m, null));
        Assert.Equal(1000m, CatalogPricing.ProductFinalPrice(1000m, -5m));
        Assert.Equal(1000m, CatalogPricing.ProductFinalPrice(1000m, 150m));
    }

    [Theory]
    [InlineData(1_290_000, 1_590_000d, 1_590_000)]
    [InlineData(1_290_000, null, 1_290_000)]
    [InlineData(1_290_000, 1_000_000d, 1_290_000)] // CompareAt nhỏ hơn giá bán → bỏ qua
    public void VariantListPrice(decimal price, double? compareAt, decimal expected) =>
        Assert.Equal(expected, CatalogPricing.VariantListPrice(price, compareAt.HasValue ? (decimal)compareAt.Value : null));

    /// <summary>Màn cũ tính Price × (1 − Discount/100): % chính xác phải tái tạo đúng giá bán, không lệch do làm tròn %.</summary>
    [Theory]
    [InlineData(1_590_000, 1_290_000)]
    [InlineData(32_990_000, 28_990_000)]
    [InlineData(4_490_000, 3_790_000)]
    public void ExactDiscountPercent_ReproducesFinalPrice(decimal list, decimal final)
    {
        var pct = CatalogPricing.ExactDiscountPercent(list, final);
        var legacy = list * (1 - pct / 100m);
        Assert.InRange(Math.Abs(legacy - final), 0m, 0.0001m);
        // Phần trăm làm tròn 2 chữ số (cột Discount cũ) thì lệch — lý do không suy giá từ % đã làm tròn
        var rounded = Math.Round(pct, 2);
        Assert.NotEqual(final, CatalogPricing.RoundVnd(list * (1 - rounded / 100m)));
    }

    [Theory]
    [InlineData(1_590_000, 1_290_000, 19)]
    [InlineData(1_000, 1_000, 0)]
    [InlineData(0, 0, 0)]
    public void DisplayDiscountPercent(decimal list, decimal final, int expected) =>
        Assert.Equal(expected, CatalogPricing.DisplayDiscountPercent(list, final));

    [Theory]
    [InlineData("Bàn phím cơ", "ban phim co")]
    [InlineData("  CHUỘT   không dây ", "chuot khong day")]
    [InlineData("Ghế lưới ngả 135°", "ghe luoi nga 135°")]
    [InlineData("Đèn LED đỏ", "den led do")]
    [InlineData(null, "")]
    public void VietnameseFold(string? input, string expected) =>
        Assert.Equal(expected, VietnameseText.Fold(input));
}
