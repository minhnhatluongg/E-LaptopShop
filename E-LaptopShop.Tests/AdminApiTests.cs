using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using E_LaptopShop.Infra;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace E_LaptopShop.Tests;

/// <summary>Các lớp dựng API trong tiến trình dùng chung biến môi trường chuỗi kết nối → chạy tuần tự.</summary>
[CollectionDefinition(Name)]
public sealed class ApiHostCollection
{
    public const string Name = "ApiHost";
}

/// <summary>CRUD quản trị: quyền, validate, audit, và tác động lên phía công khai. DB riêng (fixture riêng).</summary>
[Collection(ApiHostCollection.Name)]
public class AdminApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _f;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public AdminApiTests(ApiFactory f) => _f = f;

    private HttpClient Anon() => _f.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> As(string email)
    {
        var c = Anon();
        var res = await c.PostAsJsonAsync("/api/v1/Auth/login", new { email, password = TestDb.TestPassword });
        var token = (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("data").GetProperty("accessToken").GetString();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private static async Task<JsonElement> Body(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>(Json);

    private static async Task AssertError(HttpResponseMessage r, int status, string? errorCode = null)
    {
        var text = await r.Content.ReadAsStringAsync();
        Assert.True((int)r.StatusCode == status, $"Mong {status}, nhận {(int)r.StatusCode}: {text}");
        if (errorCode != null) Assert.Contains($"\"errorCode\":\"{errorCode}\"", text);
    }

    private async Task<int> GroupId(HttpClient admin, string code)
    {
        var groups = (await Body(await admin.GetAsync("/api/v1/admin/catalog/groups"))).GetProperty("data");
        return groups.EnumerateArray().Single(g => g.GetProperty("code").GetString() == code).GetProperty("id").GetInt32();
    }

    private T Db<T>(Func<ApplicationDbContext, T> f)
    {
        using var scope = _f.Services.CreateScope();
        return f(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    [Fact]
    public async Task AdminCatalog_RequiresPermission()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anon().GetAsync("/api/v1/admin/catalog/groups")).StatusCode);
        var customer = await As(TestDb.CustomerEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/v1/admin/catalog/groups")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/v1/admin/catalog/groups", new { code = "x-y", name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutAsJsonAsync($"/api/v1/admin/catalog/products/{_f.Ids.LaptopAlpha}/pricing",
            new { listPrice = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync($"/api/v1/products/{_f.Ids.LaptopBeta}/variants",
            new { sku = "HACK", price = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync($"/api/v1/inventory/products/{_f.Ids.MouseM1}/adjust",
            new { mode = "delta", quantity = 100, reason = "Adjustment" })).StatusCode);

        var admin = await As(TestDb.AdminEmail);
        var groups = (await Body(await admin.GetAsync("/api/v1/admin/catalog/groups"))).GetProperty("data");
        Assert.Equal(5, groups.GetArrayLength());
    }

    [Fact]
    public async Task Groups_Validation_And_Protection()
    {
        var admin = await As(TestDb.AdminEmail);
        var created = await admin.PostAsJsonAsync("/api/v1/admin/catalog/groups", new { code = "tai-nghe", name = "Tai nghe" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Body(created)).GetProperty("data").GetProperty("id").GetInt32();

        await AssertError(await admin.PostAsJsonAsync("/api/v1/admin/catalog/groups", new { code = "tai-nghe", name = "Trùng" }), 409, "GROUP_CODE_EXISTS");
        await AssertError(await admin.PostAsJsonAsync("/api/v1/admin/catalog/groups", new { code = "Tai Nghe", name = "Sai" }), 400, "INVALID_GROUP_CODE");
        await AssertError(await admin.PostAsJsonAsync("/api/v1/admin/catalog/groups", new { code = "all", name = "Sai" }), 400, "INVALID_GROUP_CODE");

        var laptop = await GroupId(admin, "laptop");
        await AssertError(await admin.PatchAsync($"/api/v1/admin/catalog/groups/{laptop}/deactivate", null), 422, "SYSTEM_GROUP");
        await AssertError(await admin.DeleteAsync($"/api/v1/admin/catalog/groups/{await GroupId(admin, "ban-phim")}"), 409, "GROUP_IN_USE");

        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/v1/admin/catalog/groups/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/admin/catalog/groups/{id}")).StatusCode);
    }

    [Fact]
    public async Task DeactivatingGroup_HidesItsProductsPublicly()
    {
        var admin = await As(TestDb.AdminEmail);
        var chuot = await GroupId(admin, "chuot");
        Assert.Equal(HttpStatusCode.OK, (await Anon().GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.MouseM1}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsync($"/api/v1/admin/catalog/groups/{chuot}/deactivate", null)).StatusCode);
        try
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Anon().GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.MouseM1}")).StatusCode);
            var batch = (await Body(await Anon().PostAsJsonAsync("/api/v1/Products/batch", new { ids = new[] { _f.Ids.MouseM1 } }))).GetProperty("data");
            Assert.Equal(0, batch.GetArrayLength());
            var all = (await Body(await Anon().GetAsync("/api/v1/Products/GetAllProducts?group=all&isActive=true&pageSize=50"))).GetProperty("data");
            Assert.DoesNotContain(all.GetProperty("items").EnumerateArray(), p => p.GetProperty("id").GetInt32() == _f.Ids.MouseM1);
            // Không mua được
            var order = await Anon().PostAsJsonAsync("/api/v1/Orders/guest", new
            {
                fullName = "Khach", phone = "0900000002", address = "1 Test", paymentMethod = "COD",
                items = new[] { new { productId = _f.Ids.MouseM1, quantity = 1 } },
            });
            await AssertError(order, 422);
            // Admin vẫn xem được
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.MouseM1}")).StatusCode);
        }
        finally
        {
            await admin.PatchAsync($"/api/v1/admin/catalog/groups/{chuot}/activate", null);
        }
        Assert.Equal(HttpStatusCode.OK, (await Anon().GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.MouseM1}")).StatusCode);
    }

    [Fact]
    public async Task Category_GroupMustMatchParent()
    {
        var admin = await As(TestDb.AdminEmail);
        var keyboard = await GroupId(admin, "ban-phim");
        var mismatch = await admin.PostAsJsonAsync("/api/v1/Categories",
            new { requestDto = new { name = "Lót chuột sai nhóm", parentId = _f.Ids.MouseCategory, groupId = keyboard } });
        await AssertError(mismatch, 422, "CATEGORY_GROUP_MISMATCH");

        var ok = await admin.PostAsJsonAsync("/api/v1/Categories",
            new { requestDto = new { name = "Lót chuột", parentId = _f.Ids.MouseCategory } });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var newId = (await Body(ok)).GetProperty("data").GetProperty("id").GetInt32();
        // Thừa hưởng nhóm của cha: xuất hiện trong cây danh mục công khai của nhóm chuột
        var tree = (await Body(await Anon().GetAsync("/api/v1/Catalog/categories/tree?group=chuot"))).GetProperty("data");
        var children = tree[0].GetProperty("categories").EnumerateArray()
            .SelectMany(c => c.GetProperty("children").EnumerateArray()).Select(c => c.GetProperty("id").GetInt32());
        Assert.Contains(newId, children);
    }

    [Fact]
    public async Task Specs_ValidatedAgainstGroupAttributeSet()
    {
        var admin = await As(TestDb.AdminEmail);
        var url = $"/api/v1/admin/catalog/products/{_f.Ids.KeyboardK2}/specs";

        await AssertError(await admin.PutAsJsonAsync(url, new object[] { new { attributeCode = "dpi", number = 1000 } }), 422, "ATTRIBUTE_NOT_IN_GROUP");
        await AssertError(await admin.PutAsJsonAsync(url + "?draft=true",
            new object[] { new { attributeCode = "switch", valueSlugs = new[] { "red", "brown" } } }), 400, "INVALID_SPECS");
        await AssertError(await admin.PutAsJsonAsync(url + "?draft=true",
            new object[] { new { attributeCode = "hot-swap", text = "co" } }), 400, "INVALID_SPECS");

        var ok = await admin.PutAsJsonAsync(url, new object[]
        {
            new { attributeCode = "switch", valueSlugs = new[] { "brown" } },
            new { attributeCode = "hot-swap", @bool = true },
        });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        // Công khai: lọc theo thông số vừa ghi
        var hot = (await Body(await Anon().GetAsync("/api/v1/Products/GetAllProducts?group=ban-phim&attr=hot-swap:true&isActive=true"))).GetProperty("data");
        Assert.Contains(hot.GetProperty("items").EnumerateArray(), p => p.GetProperty("id").GetInt32() == _f.Ids.KeyboardK2);

        // Number ngoài Min/Max của thuộc tính
        await AssertError(await admin.PutAsJsonAsync($"/api/v1/admin/catalog/products/{_f.Ids.MouseM1}/specs?draft=true",
            new object[] { new { attributeCode = "dpi", number = 60000 } }), 400, "INVALID_SPECS");
        Assert.True(Db(db => db.AuditLogs.Any(a => a.EntityName == "Product" && a.EntityId == _f.Ids.KeyboardK2.ToString())));
    }

    [Fact]
    public async Task Variant_Create_Inventory_Default_Delete()
    {
        var admin = await As(TestDb.AdminEmail);
        var create = await admin.PostAsJsonAsync($"/api/v1/products/{_f.Ids.LaptopBeta}/variants",
            new { sku = "T-BETA-16G", name = "16GB", price = 9_500_000, compareAtPrice = 10_000_000, stockQuantity = 4 });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var vid = (await Body(create)).GetProperty("data").GetProperty("id").GetInt32();

        var (stock, history, mirror, isDefault) = Db(db => (
            db.Inventories.Single(i => i.VariantId == vid).CurrentStock,
            db.InventoryHistories.Where(h => h.Inventory.VariantId == vid).Sum(h => h.Quantity),
            db.ProductVariants.Single(v => v.Id == vid).StockQuantity,
            db.ProductVariants.Single(v => v.Id == vid).IsDefault));
        Assert.Equal(4, stock);
        Assert.Equal(4, history);   // lịch sử mở kho = tồn
        Assert.Equal(4, mirror);
        Assert.True(isDefault);     // biến thể đầu tiên tự thành mặc định
        // Products.InStock = tổng dòng biến thể (dòng cấp sản phẩm cũ = 2 không được cộng)
        Assert.Equal(4, Db(db => db.Products.Single(x => x.Id == _f.Ids.LaptopBeta).InStock));

        // Công khai: bán theo biến thể, đúng giá biến thể, không giảm thêm
        var p = (await Body(await Anon().GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.LaptopBeta}"))).GetProperty("data");
        Assert.Equal(9_500_000m, p.GetProperty("finalPrice").GetDecimal());
        Assert.Equal(10_000_000m, p.GetProperty("listPrice").GetDecimal());
        Assert.Equal(vid, p.GetProperty("defaultVariantId").GetInt32());

        await AssertError(await admin.PostAsJsonAsync($"/api/v1/products/{_f.Ids.LaptopBeta}/variants",
            new { sku = "t-beta-16g", price = 1 }), 409, "SKU_EXISTS");
        await AssertError(await admin.PostAsJsonAsync($"/api/v1/products/{_f.Ids.LaptopBeta}/variants",
            new { sku = "T-BETA-BAD", price = 10, compareAtPrice = 5 }), 400, "INVALID_VARIANT");

        // Không tồn, không lịch sử → xóa hẳn; có tồn → chỉ ngừng bán
        var empty = await admin.PostAsJsonAsync($"/api/v1/products/{_f.Ids.LaptopBeta}/variants",
            new { sku = "T-BETA-EMPTY", price = 9_000_000, stockQuantity = 0 });
        var emptyId = (await Body(empty)).GetProperty("data").GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/v1/variants/{emptyId}")).StatusCode);
        Assert.False(Db(db => db.ProductVariants.Any(v => v.Id == emptyId)));

        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/v1/variants/{vid}")).StatusCode);
        Assert.False(Db(db => db.ProductVariants.Single(v => v.Id == vid).IsActive));
    }

    [Fact]
    public async Task StockAdjust_ByVariant()
    {
        var admin = await As(TestDb.AdminEmail);
        var url = $"/api/v1/inventory/products/{_f.Ids.KeyboardK2}/adjust";
        await AssertError(await admin.PostAsJsonAsync(url, new { mode = "delta", quantity = 5, reason = "Adjustment", note = "Kiem tra tu dong" }), 422, "VARIANT_REQUIRED");
        await AssertError(await admin.PostAsJsonAsync(url, new { variantId = _f.Ids.K1Variant, mode = "delta", quantity = 5, reason = "Adjustment", note = "Kiem tra tu dong" }),
            400, "VARIANT_NOT_IN_PRODUCT");

        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsJsonAsync(url, new { variantId = _f.Ids.K2Brown, mode = "delta", quantity = 5, reason = "Adjustment", note = "Kiem tra tu dong" })).StatusCode);
        var (row, variantMirror, productMirror, redRow) = Db(db => (
            db.Inventories.Single(i => i.VariantId == _f.Ids.K2Brown).CurrentStock,
            db.ProductVariants.Single(v => v.Id == _f.Ids.K2Brown).StockQuantity,
            db.Products.Single(x => x.Id == _f.Ids.KeyboardK2).InStock,
            db.Inventories.Single(i => i.VariantId == _f.Ids.K2Red).CurrentStock));
        Assert.Equal(5, row);
        Assert.Equal(5, variantMirror);
        Assert.Equal(redRow + 5, productMirror);

        // Biến thể Brown giờ mua được
        var detail = (await Body(await Anon().GetAsync($"/api/v1/ProductDetail/{_f.Ids.KeyboardK2}"))).GetProperty("data");
        var brown = detail.GetProperty("variants").EnumerateArray().Single(v => v.GetProperty("id").GetInt32() == _f.Ids.K2Brown);
        Assert.True(brown.GetProperty("isAvailable").GetBoolean());
    }

    [Fact]
    public async Task Pricing_UpdatesFinalPrice_And_PriceHistory()
    {
        var admin = await As(TestDb.AdminEmail);
        var url = $"/api/v1/admin/catalog/products/{_f.Ids.LaptopAlpha}/pricing";
        await AssertError(await admin.PutAsJsonAsync(url, new { discountPercent = 120 }), 400, "INVALID_PRICING");
        await AssertError(await admin.PutAsJsonAsync($"/api/v1/admin/catalog/products/{_f.Ids.KeyboardK2}/pricing",
            new { listPrice = 1_000_000 }), 400, "PRODUCT_HAS_VARIANTS");

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(url, new { listPrice = 21_000_000, discountPercent = 10 })).StatusCode);
        var p = (await Body(await Anon().GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.LaptopAlpha}"))).GetProperty("data");
        Assert.Equal(18_900_000m, p.GetProperty("finalPrice").GetDecimal());

        var history = (await Body(await admin.GetAsync($"/api/v1/Products/GetPriceHistory/{_f.Ids.LaptopAlpha}"))).GetProperty("data");
        Assert.True(history.GetArrayLength() >= 1);
        Assert.All(history.EnumerateArray(), h => Assert.Equal(_f.Ids.LaptopAlpha,
            JsonDocument.Parse(h.GetProperty("metadata").GetString()!).RootElement.GetProperty("productId").GetInt32()));

        // Giá biến thể: giá bán chính xác, công khai đọc lại đúng
        var vurl = $"/api/v1/admin/catalog/products/{_f.Ids.KeyboardK2}/pricing";
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(vurl,
            new { variants = new[] { new { id = _f.Ids.K2Red, price = 949_000, compareAtPrice = 990_000 } } })).StatusCode);
        var k2 = (await Body(await Anon().GetAsync($"/api/v1/ProductDetail/{_f.Ids.KeyboardK2}"))).GetProperty("data");
        var red = k2.GetProperty("variants").EnumerateArray().Single(v => v.GetProperty("id").GetInt32() == _f.Ids.K2Red);
        Assert.Equal(949_000m, red.GetProperty("finalPrice").GetDecimal());
        Assert.Equal(990_000m, red.GetProperty("listPrice").GetDecimal());

        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/v1/admin/catalog/products/{_f.Ids.MouseM1}/featured",
            new { isFeatured = true })).StatusCode);
        var home = (await Body(await Anon().GetAsync("/api/v1/Catalog/home"))).GetProperty("data");
        Assert.Contains(home.GetProperty("featured").GetProperty("items").EnumerateArray(),
            i => i.GetProperty("product").GetProperty("id").GetInt32() == _f.Ids.MouseM1);
    }
}
