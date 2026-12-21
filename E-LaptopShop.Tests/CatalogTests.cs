using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace E_LaptopShop.Tests;

[Collection(DbCollection.Name)]
public class CatalogTests
{
    private readonly TestDb _db;
    public CatalogTests(TestDb db) => _db = db;

    private async Task<T> With<T>(Func<ICatalogService, Task<T>> f)
    {
        await using var scope = _db.Scope();
        return await f(scope.ServiceProvider.GetRequiredService<ICatalogService>());
    }

    private Task<Application.Common.Pagination.PagedResult<Application.DTOs.ProductDto>> Search(CatalogProductSearch s) =>
        With(c => c.SearchProductsAsync(s));

    [Fact]
    public async Task Search_KeyboardGroup_UnaccentedQuery_FindsAccentedNames()
    {
        var r = await Search(new() { Group = "ban-phim", Search = "ban phim", IsActive = true, PageNumber = 1, PageSize = 12 });
        var ids = r.Items.Select(p => p.Id).ToHashSet();
        Assert.Contains(_db.Ids.KeyboardK1, ids);
        Assert.Contains(_db.Ids.KeyboardK2, ids);
        Assert.Equal(2, r.TotalCount);
        // Sản phẩm ẩn / thuộc danh mục ẩn không lộ ra
        Assert.DoesNotContain(_db.Ids.HiddenKeyboard, ids);
        Assert.DoesNotContain(_db.Ids.KeyboardInHiddenCategory, ids);
        Assert.All(r.Items, p => Assert.Equal("ban-phim", p.GroupCode));
    }

    [Fact]
    public async Task Search_NoGroup_StorefrontDefaultsToLaptop()
    {
        var r = await Search(new() { IsActive = true, PageSize = 50 });
        Assert.All(r.Items, p => Assert.Equal("laptop", p.GroupCode));
        Assert.Equal(2, r.TotalCount);

        var all = await Search(new() { Group = "all", IsActive = true, PageSize = 50 });
        Assert.Equal(5, all.TotalCount); // 2 laptop + 2 bàn phím + 1 chuột hiển thị công khai
    }

    [Fact]
    public async Task Search_FinalPriceFilter_UsesExactVariantPrice()
    {
        // K1 bán 1.290.000 (biến thể), K2 rẻ nhất 990.000 → khoảng 1.2tr–1.3tr chỉ còn K1
        var r = await Search(new() { Group = "ban-phim", FinalPriceMin = 1_200_000, FinalPriceMax = 1_300_000, IsActive = true });
        var p = Assert.Single(r.Items);
        Assert.Equal(_db.Ids.KeyboardK1, p.Id);
        Assert.Equal(1_290_000m, p.FinalPrice);
        Assert.Equal(1_590_000m, p.ListPrice);
        // Màn cũ: Price × (1 − Discount/100) phải ra đúng giá bán, không giảm hai lần
        Assert.Equal(1_290_000m, Math.Round(p.Price * (1 - (p.Discount ?? 0) / 100m), 0));
        Assert.True(p.IsOnSale);
    }

    [Fact]
    public async Task Search_ProductWithoutVariants_DiscountAppliedOnce()
    {
        var r = await Search(new() { Group = "laptop", Search = "alpha", IsActive = true });
        var p = Assert.Single(r.Items);
        Assert.Equal(20_000_000m, p.ListPrice);
        Assert.Equal(18_000_000m, p.FinalPrice);
        Assert.False(p.HasVariants);
        Assert.Contains("Intel Core i7", p.SpecSummary); // cột thông số laptop cũ vẫn hiển thị
    }

    [Fact]
    public async Task Search_NoResults_And_Paging()
    {
        var none = await Search(new() { Group = "ban-phim", Search = "khong-ton-tai-xyz", IsActive = true });
        Assert.Empty(none.Items);
        Assert.Equal(0, none.TotalCount);

        var p1 = await Search(new() { Group = "all", IsActive = true, PageNumber = 1, PageSize = 2, SortBy = "name" });
        var p2 = await Search(new() { Group = "all", IsActive = true, PageNumber = 2, PageSize = 2, SortBy = "name" });
        var p3 = await Search(new() { Group = "all", IsActive = true, PageNumber = 3, PageSize = 2, SortBy = "name" });
        Assert.Equal(5, p1.TotalCount);
        Assert.Equal(3, p1.TotalPages);
        var seen = p1.Items.Concat(p2.Items).Concat(p3.Items).Select(p => p.Id).ToList();
        Assert.Equal(5, seen.Distinct().Count()); // sắp xếp ổn định: không trùng, không sót giữa các trang
    }

    [Fact]
    public async Task Sort_ByRealDiscountAndFinalPrice()
    {
        // K1: biến thể 1.290.000 / 1.590.000 (~18,9%) — K2 không giảm. Sắp theo % thật, không theo cột Discount.
        var byDiscount = await Search(new() { Group = "ban-phim", SortBy = "discount", IsAscending = false, IsActive = true });
        Assert.Equal(_db.Ids.KeyboardK1, byDiscount.Items.First().Id);
        var byPrice = await Search(new() { Group = "ban-phim", SortBy = "finalPrice", IsAscending = true, IsActive = true });
        Assert.Equal(new[] { _db.Ids.KeyboardK2, _db.Ids.KeyboardK1 }, byPrice.Items.Select(p => p.Id)); // 990.000 < 1.290.000
    }

    [Fact]
    public async Task InStockFilter_UsesSellableUnits_NotMirrorColumn()
    {
        // K2: biến thể Red còn hàng; cột InStock có thể lệch — lọc theo dòng tồn của biến thể
        var inStock = await Search(new() { Group = "ban-phim", InStock = true, IsActive = true });
        Assert.Contains(inStock.Items, p => p.Id == _db.Ids.KeyboardK2);
        Assert.All(inStock.Items, p => Assert.True(p.IsAvailable));
        var outOfStock = await Search(new() { Group = "ban-phim", InStock = false, IsActive = true });
        Assert.All(outOfStock.Items, p => Assert.False(p.IsAvailable));
    }

    [Fact]
    public async Task Search_CategoryIncludesSubcategories()
    {
        var withSub = await Search(new() { CategoryId = _db.Ids.KeyboardRootCategory, IncludeSubcategories = true, IsActive = true });
        Assert.Contains(withSub.Items, p => p.Id == _db.Ids.KeyboardK1); // K1 nằm ở danh mục con
        var exact = await Search(new() { CategoryId = _db.Ids.KeyboardRootCategory, IncludeSubcategories = false, IsActive = true });
        Assert.DoesNotContain(exact.Items, p => p.Id == _db.Ids.KeyboardK1);
    }

    [Fact]
    public async Task Search_AttributeFilters()
    {
        var red = await Search(new() { Group = "ban-phim", Attr = new[] { "switch:red" }, IsActive = true });
        Assert.Equal(new[] { _db.Ids.KeyboardK1, _db.Ids.KeyboardK2 }.OrderBy(x => x), red.Items.Select(p => p.Id).OrderBy(x => x));
        var brown = await Search(new() { Group = "ban-phim", Attr = new[] { "switch:brown" }, IsActive = true });
        Assert.Equal(_db.Ids.KeyboardK2, Assert.Single(brown.Items).Id); // giá trị đến từ biến thể
        var hot = await Search(new() { Group = "ban-phim", Attr = new[] { "hot-swap:true" }, IsActive = true });
        Assert.Equal(_db.Ids.KeyboardK1, Assert.Single(hot.Items).Id);
        var dpi = await Search(new() { Group = "chuot", Attr = new[] { "dpi:20000-30000" }, IsActive = true });
        Assert.Equal(_db.Ids.MouseM1, Assert.Single(dpi.Items).Id);
        var dpiOut = await Search(new() { Group = "chuot", Attr = new[] { "dpi:30001-" }, IsActive = true });
        Assert.Empty(dpiOut.Items);
    }

    [Fact]
    public async Task Search_UnknownGroup_IsValidationError() =>
        await Assert.ThrowsAsync<ValidationException>(() => Search(new() { Group = "khong-co", IsActive = true }));

    [Fact]
    public async Task Search_NonStaffCannotSeeHiddenEvenWithIsActiveFalse()
    {
        var r = await Search(new() { Group = "ban-phim", IsActive = false, CallerIsStaff = false });
        Assert.DoesNotContain(r.Items, p => p.Id == _db.Ids.HiddenKeyboard);
        var staff = await Search(new() { Group = "ban-phim", IsActive = false, CallerIsStaff = true });
        Assert.Contains(staff.Items, p => p.Id == _db.Ids.HiddenKeyboard);
    }

    [Fact]
    public async Task Batch_HidesHiddenForPublic_KeepsOrder()
    {
        var ids = new[] { _db.Ids.MouseM1, _db.Ids.HiddenKeyboard, _db.Ids.LaptopAlpha, _db.Ids.KeyboardInHiddenCategory };
        var pub = await With(c => c.GetByIdsAsync(ids, includeHidden: false, withVariants: true));
        Assert.Equal(new[] { _db.Ids.MouseM1, _db.Ids.LaptopAlpha }, pub.Select(p => p.Id));
        var staff = await With(c => c.GetByIdsAsync(ids, includeHidden: true, withVariants: true));
        Assert.Equal(4, staff.Count);
    }

    [Fact]
    public async Task Visibility_HiddenCategoryHidesProduct()
    {
        Assert.False(await With(c => c.IsPubliclyVisibleAsync(_db.Ids.KeyboardInHiddenCategory)));
        Assert.False(await With(c => c.IsPubliclyVisibleAsync(_db.Ids.HiddenKeyboard)));
        Assert.True(await With(c => c.IsPubliclyVisibleAsync(_db.Ids.KeyboardK1)));
    }

    [Fact]
    public async Task Groups_Tree_Filters()
    {
        var groups = await With(c => c.GetGroupsAsync());
        Assert.Equal(new[] { "laptop", "pc", "ghe-gaming", "chuot", "ban-phim" }.OrderBy(x => x), groups.Select(g => g.Code).OrderBy(x => x));
        Assert.Equal(2, groups.Single(g => g.Code == "ban-phim").ProductCount);

        var tree = await With(c => c.GetCategoryTreeAsync("ban-phim"));
        var root = Assert.Single(Assert.Single(tree).Categories);
        Assert.Equal(_db.Ids.KeyboardRootCategory, root.Id);
        Assert.Contains(root.Children, c => c.Id == _db.Ids.KeyboardChildCategory);

        var f = await With(c => c.GetFiltersAsync("ban-phim", null, true));
        Assert.Equal(2, f.TotalProducts);
        var sw = f.Attributes.Single(a => a.Code == "switch");
        Assert.Equal(2, sw.Options.Single(o => o.Key == "red").Count);
        Assert.Equal(1, sw.Options.Single(o => o.Key == "brown").Count);
        Assert.Equal(990_000m, f.Price.Min);
        Assert.Equal(1_290_000m, f.Price.Max);
    }

    [Fact]
    public async Task Compare_SameGroupOnly_MaxThree()
    {
        var ok = await With(c => c.CompareAsync(new[] { _db.Ids.KeyboardK1, _db.Ids.KeyboardK2 }));
        Assert.Equal(2, ok.Products.Count);
        Assert.Contains(ok.Rows, r => r.Code == "switch");
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            With(c => c.CompareAsync(new[] { _db.Ids.KeyboardK1, _db.Ids.MouseM1 })));
        await Assert.ThrowsAsync<ValidationException>(() =>
            With(c => c.CompareAsync(new[] { 1, 2, 3, 4 })));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            With(c => c.CompareAsync(new[] { _db.Ids.KeyboardK1, _db.Ids.HiddenKeyboard })));
    }

    [Fact]
    public async Task Detail_Specs_And_VariantAxes()
    {
        var detail = await With(async c =>
        {
            await using var scope = _db.Scope();
            var svc = scope.ServiceProvider.GetRequiredService<IProductDetailService>();
            var d = await svc.GetProductDetailAsync(_db.Ids.KeyboardK2);
            await c.EnrichDetailAsync(d!);
            return d!;
        });
        Assert.Equal("ban-phim", detail.GroupCode);
        Assert.True(detail.HasVariants);
        Assert.Null(detail.DefaultVariantId); // 2 biến thể, không có mặc định → khách phải chọn
        var axis = Assert.Single(detail.VariantAxes);
        Assert.Equal("switch", axis.AttributeCode);
        Assert.Equal(2, detail.Variants.Count);
        Assert.False(detail.Variants.Single(v => v.Id == _db.Ids.K2Brown).IsAvailable); // hết hàng
        Assert.Equal(990_000m, detail.FinalPrice);
    }

    [Fact]
    public async Task QuickSearch_And_Home()
    {
        var q = await With(c => c.QuickSearchAsync("chuot", null, 8));
        Assert.Contains(q.Items, i => i.Id == _db.Ids.MouseM1);
        var home = await With(c => c.GetHomeAsync(30, 8));
        // Chưa có đơn hàng → mục "bán chạy" phải ghi đúng nguồn dự phòng, không giả "bán chạy"
        Assert.Equal("newest", home.BestSellers.Source); // không có sản phẩm nổi bật nào trong seed
        Assert.DoesNotContain(home.BestSellers.Items, i => i.Product.Id == _db.Ids.HiddenKeyboard);
    }
}
