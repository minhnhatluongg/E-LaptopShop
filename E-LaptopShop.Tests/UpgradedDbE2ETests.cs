using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using E_LaptopShop.Infra;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace E_LaptopShop.Tests;

/// <summary>Chỉ chạy khi đặt ELS_E2E_DB (tên DB LocalDB "ELS_Test_*" đã chạy 21 apply + 22 seed).</summary>
public sealed class E2EFactAttribute : FactAttribute
{
    public E2EFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ELS_E2E_DB")))
            Skip = "Đặt ELS_E2E_DB=ELS_Test_MG_Legacy (hoặc ELS_Test_MG_Fresh) để chạy E2E trên DB đã nâng cấp.";
    }
}

/// <summary>API trong tiến trình trỏ vào DB thử nghiệm đã có sẵn. Không tạo, không xóa DB; test chỉ đọc catalog.</summary>
public sealed class ExistingDbApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string? DatabaseName { get; } = Environment.GetEnvironmentVariable("ELS_E2E_DB")?.Trim();
    private string _cs = "";
    private string? _previousEnv;

    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(DatabaseName)) return;
        if (!DatabaseName.StartsWith("ELS_Test_", StringComparison.Ordinal))
            throw new InvalidOperationException("ELS_E2E_DB phải là DB thử nghiệm tên ELS_Test_*.");
        _cs = $@"Server=(localdb)\MSSQLLocalDB;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";
        _previousEnv = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _cs);
        await using var scope = Services.CreateAsyncScope();
        var conn = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetDbConnection();
        if (conn.Database != DatabaseName || !conn.DataSource.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("API không trỏ vào DB thử nghiệm — dừng.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _cs);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        if (!string.IsNullOrEmpty(DatabaseName)) await base.DisposeAsync();
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _previousEnv);
    }
}

[Collection(ApiHostCollection.Name)]
public class UpgradedDbE2ETests : IClassFixture<ExistingDbApiFactory>
{
    private readonly ExistingDbApiFactory _f;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public UpgradedDbE2ETests(ExistingDbApiFactory f) => _f = f;

    private sealed record DemoRow(string Slug, string Name, string Group, string Image, string[] Specs, decimal Price, decimal Original);

    private static List<DemoRow> Demo() =>
        JsonSerializer.Deserialize<List<DemoRow>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "gear-demo.json")), Json)!;

    private static async Task<JsonElement> Data(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("data");
    }

    [E2EFact]
    public async Task Demo16_ExactPrices_Images_PerGroup()
    {
        var c = _f.CreateClient();
        var demo = Demo();
        Assert.Equal(16, demo.Count);

        await using (var scope = _f.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(16, await db.ProductVariants.CountAsync(v => v.SKU.StartsWith("DEMO-")));
        }

        foreach (var row in demo)
        {
            var sku = "DEMO-" + row.Slug.ToUpperInvariant();
            var page = await Data(await c.GetAsync(
                $"/api/v1/Products/GetAllProducts?group={row.Group}&search={Uri.EscapeDataString(sku)}&isActive=true&pageSize=5"));
            var p = page.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("sku").GetString() == sku);
            Assert.Equal(row.Group, p.GetProperty("groupCode").GetString());
            Assert.Equal(row.Price, p.GetProperty("finalPrice").GetDecimal());     // giá bán đúng JSON, không giảm hai lần
            Assert.Equal(row.Original, p.GetProperty("listPrice").GetDecimal());
            Assert.True(p.GetProperty("isAvailable").GetBoolean());
            var img = p.GetProperty("mainImageUrl").GetString();
            Assert.Equal(row.Image, img);
            var file = await c.GetAsync(img);
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("image/webp", file.Content.Headers.ContentType?.MediaType);

            // Chi tiết theo id: biến thể mặc định + thông số
            var detail = await Data(await c.GetAsync($"/api/v1/ProductDetail/{p.GetProperty("id").GetInt32()}"));
            Assert.Equal(row.Price, detail.GetProperty("finalPrice").GetDecimal());
            Assert.True(detail.GetProperty("specs").GetArrayLength() > 0);
        }

        foreach (var g in demo.Select(d => d.Group).Distinct())
        {
            var page = await Data(await c.GetAsync($"/api/v1/Products/GetAllProducts?group={g}&isActive=true&pageSize=12"));
            Assert.True(page.GetProperty("totalCount").GetInt32() >= 4);
            var filters = await c.GetAsync($"/api/v1/Catalog/filters?group={g}");
            Assert.Equal(HttpStatusCode.OK, filters.StatusCode);
        }
    }

    [E2EFact]
    public async Task UnaccentedKeyboardSearch_And_LaptopDefaultUnchanged()
    {
        var c = _f.CreateClient();
        var kb = await Data(await c.GetAsync("/api/v1/Products/GetAllProducts?group=ban-phim&search=ban%20phim&pageNumber=1&pageSize=12&isActive=true"));
        var skus = kb.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("sku").GetString()).ToList();
        Assert.Equal(4, skus.Count(s => s != null && s.StartsWith("DEMO-BAN-PHIM-")));

        // Màn laptop cũ (không truyền group) không thấy hàng gear
        var laptops = await Data(await c.GetAsync("/api/v1/Products/GetAllProducts?isActive=true&pageSize=50"));
        Assert.All(laptops.GetProperty("items").EnumerateArray(), x => Assert.Equal("laptop", x.GetProperty("groupCode").GetString()));

        var home = await Data(await c.GetAsync("/api/v1/Catalog/home"));
        // Mỗi nhóm có hàng hiển thị đều có kệ trên trang chủ (laptop + 4 nhóm gear)
        Assert.Equal(5, home.GetProperty("groups").GetArrayLength());
        var groups = await Data(await c.GetAsync("/api/v1/Catalog/groups"));
        Assert.Equal(5, groups.GetArrayLength());
    }
}
