using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using E_LaptopShop.Infra;
using E_LaptopShop.Infra.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace E_LaptopShop.Tests;

/// <summary>
/// API chạy trong tiến trình test (TestServer, không mở cổng) trên DB LocalDB riêng "ELS_Test_Api_*".
/// Chuỗi kết nối được ép bằng biến môi trường (ưu tiên hơn appsettings.json) và kiểm tra đích trước khi chạy.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string DatabaseName { get; } = $"ELS_Test_Api_{Guid.NewGuid():N}"[..29];
    public TestDb.SeedIds Ids { get; } = new();
    private string _cs = "";
    private string? _previousEnv;

    public async Task InitializeAsync()
    {
        _cs = $@"Server=(localdb)\MSSQLLocalDB;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";
        var opts = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_cs).Options;
        await using (var db = new ApplicationDbContext(opts))
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
            await TestDb.SeedAsync(db, new PasswordHasher(), Ids);
        }
        _previousEnv = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _cs);

        // Kiểm tra đích: DbContext của API phải trỏ đúng DB test vừa tạo
        await using var scope = Services.CreateAsyncScope();
        var apiDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetDbConnection();
        if (apiDb.Database != DatabaseName || !apiDb.DataSource.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("API test không trỏ vào DB LocalDB thử nghiệm — dừng.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _cs);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _previousEnv);
        if (Environment.GetEnvironmentVariable("ELS_TEST_KEEP_DB") == "1") return;
        var opts = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_cs).Options;
        await using var db = new ApplicationDbContext(opts);
        if (db.Database.GetDbConnection().Database.StartsWith("ELS_Test_", StringComparison.Ordinal))
            await db.Database.EnsureDeletedAsync();
    }
}

[Collection(ApiHostCollection.Name)]
public class ApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _f;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public ApiTests(ApiFactory f) => _f = f;

    private HttpClient Anon() => _f.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> As(string email)
    {
        var c = Anon();
        var res = await c.PostAsJsonAsync("/api/v1/Auth/login", new { email, password = TestDb.TestPassword });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>(Json);
        var token = body.GetProperty("data").GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrEmpty(token));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private static async Task<JsonElement> Body(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>(Json);

    [Fact]
    public async Task OpenApi_Generates_WithNewEndpoints()
    {
        var res = await Anon().GetAsync("/swagger/v1/swagger.json");
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == HttpStatusCode.OK, text.Length > 600 ? text[..600] : text);
        var paths = JsonDocument.Parse(text).RootElement.GetProperty("paths");
        foreach (var path in new[]
                 {
                     "/api/v1/Catalog/groups", "/api/v1/Catalog/categories/tree", "/api/v1/Catalog/filters",
                     "/api/v1/Catalog/search/quick", "/api/v1/Catalog/products/{id}/related", "/api/v1/Catalog/compare",
                     "/api/v1/Catalog/home", "/api/v1/ShoppingCart/merge", "/api/v1/Products/batch",
                 })
            Assert.True(paths.TryGetProperty(path, out _), "Thiếu trong OpenAPI: " + path);
    }

    [Fact]
    public async Task Login_WrongPassword_IsRejected()
    {
        var res = await Anon().PostAsJsonAsync("/api/v1/Auth/login", new { email = TestDb.CustomerEmail, password = "sai-mat-khau" });
        Assert.True(res.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest);
        Assert.False((await Body(res)).GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task GetAllProducts_KeyboardGroup_Contract()
    {
        var res = await Anon().GetAsync("/api/v1/Products/GetAllProducts?group=ban-phim&search=ban%20phim&pageNumber=1&pageSize=12&isActive=true");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await Body(res);
        Assert.True(body.GetProperty("success").GetBoolean());
        var data = body.GetProperty("data");
        Assert.Equal(2, data.GetProperty("totalCount").GetInt32());
        foreach (var p in data.GetProperty("items").EnumerateArray())
        {
            Assert.Equal("ban-phim", p.GetProperty("groupCode").GetString());
            Assert.True(p.TryGetProperty("finalPrice", out _));
            Assert.False(p.TryGetProperty("costPrice", out _)); // không lộ giá vốn
        }
    }

    [Fact]
    public async Task GetAllProducts_UnknownGroup_Is400Envelope()
    {
        var res = await Anon().GetAsync("/api/v1/Products/GetAllProducts?group=khong-co");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await Body(res);
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.True(body.TryGetProperty("errorCode", out _));
    }

    [Fact]
    public async Task HiddenProduct_404ForPublic_VisibleForAdmin()
    {
        var pub = await Anon().GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.HiddenKeyboard}");
        Assert.Equal(HttpStatusCode.NotFound, pub.StatusCode);
        var detail = await Anon().GetAsync($"/api/v1/ProductDetail/{_f.Ids.KeyboardInHiddenCategory}");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        var admin = await As(TestDb.AdminEmail);
        var res = await admin.GetAsync($"/api/v1/Products/GetProductById/{_f.Ids.HiddenKeyboard}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Batch_SkipsHiddenForPublic()
    {
        var res = await Anon().PostAsJsonAsync("/api/v1/Products/batch",
            new { ids = new[] { _f.Ids.MouseM1, _f.Ids.HiddenKeyboard, _f.Ids.KeyboardK2 } });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var ids = (await Body(res)).GetProperty("data").EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(new[] { _f.Ids.MouseM1, _f.Ids.KeyboardK2 }, ids);
        var k2 = (await Body(await Anon().PostAsJsonAsync("/api/v1/Products/batch", new { ids = new[] { _f.Ids.KeyboardK2 } })))
            .GetProperty("data")[0];
        Assert.Equal(2, k2.GetProperty("variants").GetArrayLength());
    }

    [Fact]
    public async Task AdminEndpoints_RequireAuthAndPermission()
    {
        var anon = await Anon().GetAsync($"/api/v1/Products/GetPriceHistory/{_f.Ids.LaptopAlpha}");
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
        var customer = await As(TestDb.CustomerEmail);
        var forbidden = await customer.GetAsync($"/api/v1/Products/GetPriceHistory/{_f.Ids.LaptopAlpha}");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var admin = await As(TestDb.AdminEmail);
        var ok = await admin.GetAsync($"/api/v1/Products/GetPriceHistory/{_f.Ids.LaptopAlpha}");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task CatalogEndpoints()
    {
        var c = Anon();
        var groups = await Body(await c.GetAsync("/api/v1/Catalog/groups"));
        Assert.Equal(5, groups.GetProperty("data").GetArrayLength());
        var filters = await c.GetAsync("/api/v1/Catalog/filters?group=ban-phim");
        Assert.Equal(HttpStatusCode.OK, filters.StatusCode);
        var badCompare = await c.GetAsync("/api/v1/Catalog/compare?ids=1,abc");
        Assert.Equal(HttpStatusCode.BadRequest, badCompare.StatusCode);
        var crossGroup = await c.GetAsync($"/api/v1/Catalog/compare?ids={_f.Ids.KeyboardK1},{_f.Ids.MouseM1}");
        Assert.Equal((HttpStatusCode)422, crossGroup.StatusCode);
        var home = await c.GetAsync("/api/v1/Catalog/home");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    }

    [Fact]
    public async Task OldCartAndLaptopOrder_StillWork()
    {
        var c = await As(TestDb.CustomerEmail);
        // Body cũ: không có variantId
        var add = await c.PostAsJsonAsync("/api/v1/ShoppingCart/items", new { productId = _f.Ids.LaptopAlpha, quantity = 1 });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var cart = (await Body(await c.GetAsync("/api/v1/ShoppingCart"))).GetProperty("data");
        var line = cart.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("productId").GetInt32() == _f.Ids.LaptopAlpha);
        Assert.Equal(18_000_000m, line.GetProperty("unitPrice").GetDecimal());

        var variantRequired = await c.PostAsJsonAsync("/api/v1/ShoppingCart/items", new { productId = _f.Ids.KeyboardK2, quantity = 1 });
        Assert.Equal((HttpStatusCode)422, variantRequired.StatusCode);

        var key = "api-test-" + Guid.NewGuid().ToString("N")[..10];
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/Orders")
        {
            Content = JsonContent.Create(new { shippingAddressId = _f.Ids.AddressId, paymentMethod = "COD", createFromCart = true }),
        };
        req.Headers.Add("Idempotency-Key", key);
        var order = await c.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, order.StatusCode);
        var data = (await Body(order)).GetProperty("data");
        Assert.Equal(18_000_000m, data.GetProperty("subTotal").GetDecimal());

        // Gửi lại cùng Idempotency-Key → cùng đơn, không trừ kho lần hai
        var again = new HttpRequestMessage(HttpMethod.Post, "/api/v1/Orders")
        {
            Content = JsonContent.Create(new { shippingAddressId = _f.Ids.AddressId, paymentMethod = "COD", createFromCart = true }),
        };
        again.Headers.Add("Idempotency-Key", key);
        var replay = await c.SendAsync(again);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(data.GetProperty("id").GetInt32(), (await Body(replay)).GetProperty("data").GetProperty("id").GetInt32());

        // Hủy đơn của chính mình → hoàn kho đúng một lần
        await using var scope = _f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        int Stock() => db.Inventories.AsNoTracking().Single(i => i.ProductId == _f.Ids.LaptopAlpha && i.VariantId == null).CurrentStock;
        var before = Stock();
        var cancel = await c.PostAsJsonAsync($"/api/v1/Orders/{data.GetProperty("id").GetInt32()}/cancel", new { reason = "test" });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(before + 1, Stock());
        var cancelAgain = await c.PostAsJsonAsync($"/api/v1/Orders/{data.GetProperty("id").GetInt32()}/cancel", new { reason = "test" });
        Assert.Equal(HttpStatusCode.BadRequest, cancelAgain.StatusCode); // đơn đã hủy: không hủy lại, không hoàn kho lần hai
        Assert.Equal(before + 1, Stock());
    }

    [Fact]
    public async Task GuestOrder_ServerPrice_IgnoresClientPrice()
    {
        var res = await Anon().PostAsJsonAsync("/api/v1/Orders/guest", new
        {
            fullName = "Khach Vang Lai", phone = "0900000001", email = "guest.api@example.com", address = "1 Test", city = "HCM",
            paymentMethod = "COD",
            items = new[] { new { productId = _f.Ids.KeyboardK2, variantId = _f.Ids.K2Red, quantity = 1, customPrice = 1 } },
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(990_000m, (await Body(res)).GetProperty("data").GetProperty("subTotal").GetDecimal());
    }
}
