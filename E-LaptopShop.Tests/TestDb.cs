using E_LaptopShop.Application;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace E_LaptopShop.Tests;

/// <summary>
/// Database thử nghiệm riêng cho mỗi lần chạy: LocalDB, tên bắt buộc bắt đầu bằng "ELS_Test_".
/// Tạo bằng EnsureCreated (đúng model hiện tại, gồm 5 nhóm HasData), seed dữ liệu nhỏ, xóa khi xong.
/// Ghi đè server bằng biến môi trường ELS_TEST_SQL_SERVER (vẫn chỉ chấp nhận LocalDB / localhost).
/// </summary>
public sealed class TestDb : IAsyncLifetime
{
    public string DatabaseName { get; } = $"ELS_Test_Unit_{Guid.NewGuid():N}"[..30];
    public ServiceProvider Services { get; private set; } = null!;
    public SeedIds Ids { get; } = new();

    public sealed class SeedIds
    {
        public int UserId, AdminId, AddressId, LaptopAlpha, LaptopBeta, KeyboardK1, KeyboardK2, HiddenKeyboard, KeyboardInHiddenCategory, MouseM1;
        public int K1Variant, K2Red, K2Brown;
        public int KeyboardRootCategory, KeyboardChildCategory, MouseCategory, LaptopCategory;
    }

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("ELS_TEST_SQL_SERVER") ?? @"(localdb)\MSSQLLocalDB";
        // Chặn chạy nhầm vào DB thật: chỉ máy cục bộ, chỉ DB tên ELS_Test_
        if (!(server.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase)
              || server.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
              || server.StartsWith(".", StringComparison.Ordinal)))
            throw new InvalidOperationException($"Test chỉ chạy trên SQL Server cục bộ, không chạy trên '{server}'.");
        if (!DatabaseName.StartsWith("ELS_Test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Tên DB test phải bắt đầu bằng ELS_Test_.");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                $"Server={server};Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True",
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddApplicationServices();
        services.AddInfraServices(config);
        Services = services.BuildServiceProvider();

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!db.Database.GetDbConnection().Database.StartsWith("ELS_Test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Sai đích database.");
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
        await SeedAsync(db);
    }

    public async Task DisposeAsync()
    {
        if (Services == null) return;
        await using (var scope = Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (db.Database.GetDbConnection().Database.StartsWith("ELS_Test_", StringComparison.Ordinal)
                && Environment.GetEnvironmentVariable("ELS_TEST_KEEP_DB") != "1")
                await db.Database.EnsureDeletedAsync();
        }
        await Services.DisposeAsync();
    }

    public AsyncServiceScope Scope() => Services.CreateAsyncScope();

    public const string TestPassword = "Test@12345";
    public const string CustomerEmail = "khach.test@example.com";
    public const string AdminEmail = "admin.test@example.com";

    private Task SeedAsync(ApplicationDbContext db) =>
        SeedAsync(db, Services.GetRequiredService<E_LaptopShop.Domain.Repositories.IPasswordHasher>(), Ids);

    /// <summary>Dữ liệu chung cho test service và test HTTP. Vai trò lấy từ HasData (CUSTOMER/ADMIN).</summary>
    public static async Task SeedAsync(ApplicationDbContext db, E_LaptopShop.Domain.Repositories.IPasswordHasher hasher, SeedIds ids)
    {
        var Ids = ids;
        var now = DateTime.UtcNow;
        var customerRole = await db.Roles.SingleAsync(r => r.Code == "CUSTOMER");
        var adminRole = await db.Roles.SingleAsync(r => r.Code == "ADMIN");
        var user = new User { FirstName = "Khach", LastName = "Test", Email = CustomerEmail, RoleId = customerRole.Id, IsActive = true,
                              EmailConfirmed = true, PasswordHash = hasher.HashPassword(TestPassword) };
        var admin = new User { FirstName = "Admin", LastName = "Test", Email = AdminEmail, RoleId = adminRole.Id, IsActive = true,
                               EmailConfirmed = true, PasswordHash = hasher.HashPassword(TestPassword) };
        db.Users.AddRange(user, admin);
        await db.SaveChangesAsync();
        var address = new UserAddress { UserId = user.Id, FullName = "Khach Test", Phone = "0900000000", AddressLine = "1 Test",
                                        City = "HCM", District = "Q1", Ward = "P1", IsDefault = true, CountryCode = "VN" };
        db.UserAddresses.Add(address);

        var laptopGroup = await db.ProductGroups.SingleAsync(g => g.Code == "laptop");
        var keyboardGroup = await db.ProductGroups.SingleAsync(g => g.Code == "ban-phim");
        var mouseGroup = await db.ProductGroups.SingleAsync(g => g.Code == "chuot");

        var catLaptop = new Category { Name = "Laptop Gaming", Slug = "t-laptop-gaming", GroupId = laptopGroup.Id, IsActive = true };
        var catKeyboard = new Category { Name = "Bàn phím", Slug = "t-ban-phim", GroupId = keyboardGroup.Id, IsActive = true };
        var catMouse = new Category { Name = "Chuột máy tính", Slug = "t-chuot", GroupId = mouseGroup.Id, IsActive = true };
        var catHidden = new Category { Name = "Bàn phím ngừng bán", Slug = "t-ban-phim-an", GroupId = keyboardGroup.Id, IsActive = false };
        db.Categories.AddRange(catLaptop, catKeyboard, catMouse, catHidden);
        await db.SaveChangesAsync();
        // Danh mục con không gán GroupId: thừa hưởng nhóm của cha
        var catKeyboardMech = new Category { Name = "Bàn phím cơ", Slug = "t-ban-phim-co", ParentId = catKeyboard.Id, IsActive = true };
        db.Categories.Add(catKeyboardMech);

        var brand = new Brand { Name = "Test Gear", Slug = "t-gear", IsActive = true };
        db.Brands.Add(brand);

        // Thuộc tính + bộ thuộc tính theo nhóm
        var cpu = new ProductAttribute { Name = "CPU", Slug = "cpu", IsActive = true, DataType = "Option" };
        var sw = new ProductAttribute { Name = "Switch", Slug = "switch", IsActive = true, DataType = "Option" };
        var hot = new ProductAttribute { Name = "Hot swap", Slug = "hot-swap", IsActive = true, DataType = "Boolean" };
        var dpi = new ProductAttribute { Name = "DPI tối đa", Slug = "dpi", IsActive = true, DataType = "Number", Unit = "DPI", MinValue = 100, MaxValue = 50000 };
        db.ProductAttributes.AddRange(cpu, sw, hot, dpi);
        await db.SaveChangesAsync();
        var red = new ProductAttributeValue { AttributeId = sw.Id, Value = "Red", Slug = "red", DisplayOrder = 1 };
        var brown = new ProductAttributeValue { AttributeId = sw.Id, Value = "Brown", Slug = "brown", DisplayOrder = 2 };
        db.ProductAttributeValues.AddRange(red, brown);
        db.CategoryAttributes.AddRange(
            new CategoryAttribute { GroupId = laptopGroup.Id, AttributeId = cpu.Id, DisplayOrder = 1, ShowOnCard = true, IsComparable = true, Section = "Hiệu năng" },
            new CategoryAttribute { GroupId = keyboardGroup.Id, AttributeId = sw.Id, DisplayOrder = 1, IsFilterable = true, ShowOnCard = true, IsComparable = true,
                                    IsVariantOption = true, DisplayTemplate = "{value} switch", Section = "Switch" },
            new CategoryAttribute { GroupId = keyboardGroup.Id, AttributeId = hot.Id, DisplayOrder = 2, IsFilterable = true, ShowOnCard = true, IsComparable = true,
                                    DisplayTemplate = "Hot swap", Section = "Switch" },
            new CategoryAttribute { GroupId = mouseGroup.Id, AttributeId = dpi.Id, DisplayOrder = 1, IsFilterable = true, ShowOnCard = true, IsComparable = true,
                                    DisplayTemplate = "{value} DPI", Section = "Cảm biến" });
        await db.SaveChangesAsync();

        Product P(string name, string slug, int categoryId, decimal price, decimal? discount, int stock, bool active = true) => new()
        {
            Name = name, Slug = slug, CategoryId = categoryId, BrandId = brand.Id, Price = price, Discount = discount,
            InStock = stock, IsActive = active, CreatedAt = now,
        };

        var alpha = P("Laptop Gaming Alpha", "t-laptop-alpha", catLaptop.Id, 20_000_000, 10, 5);
        alpha.ProductSpecifications.Add(new ProductSpecification { CPU = "Intel Core i7" });
        var beta = P("Laptop Văn Phòng Beta", "t-laptop-beta", catLaptop.Id, 10_000_000, null, 2);
        // K1: một biến thể mặc định, còn đúng 1 chiếc (dùng cho test tranh đơn vị cuối)
        var k1 = P("Bàn phím cơ Gear K1", "t-ban-phim-k1", catKeyboardMech.Id, 1_590_000, 18.87m, 1);
        var k1v = new ProductVariant { SKU = "T-K1", Name = "Mặc định", Price = 1_290_000, CompareAtPrice = 1_590_000, StockQuantity = 1,
                                       IsActive = true, IsDefault = true, CreatedAt = now };
        k1v.AttributeValue.Add(red);
        k1.ProductVariants.Add(k1v);
        k1.ProductSpecValues.Add(new ProductSpecValue { AttributeId = sw.Id, AttributeValueId = red.Id });
        k1.ProductSpecValues.Add(new ProductSpecValue { AttributeId = hot.Id, BoolValue = true });
        // K2: hai biến thể, không có mặc định → phải chọn phiên bản
        // Discount = 50: cột phản chiếu cố ý lệch — giá/sort/lọc của sản phẩm biến thể không được dựa vào nó
        var k2 = P("Bàn phím Gear K2", "t-ban-phim-k2", catKeyboard.Id, 1_090_000, 50, 3);
        var k2r = new ProductVariant { SKU = "T-K2-RED", Name = "Red", Price = 990_000, StockQuantity = 3, IsActive = true, CreatedAt = now };
        k2r.AttributeValue.Add(red);
        var k2b = new ProductVariant { SKU = "T-K2-BRN", Name = "Brown", Price = 1_090_000, StockQuantity = 0, IsActive = true, CreatedAt = now };
        k2b.AttributeValue.Add(brown);
        k2.ProductVariants.Add(k2r);
        k2.ProductVariants.Add(k2b);
        var hiddenKb = P("Bàn phím ẩn", "t-ban-phim-an-sp", catKeyboard.Id, 500_000, null, 9, active: false);
        var kbHiddenCat = P("Bàn phím danh mục ẩn", "t-ban-phim-dm-an", catHidden.Id, 600_000, null, 9);
        var m1 = P("Chuột Gear M1", "t-chuot-m1", catMouse.Id, 500_000, null, 10);
        m1.ProductSpecValues.Add(new ProductSpecValue { AttributeId = dpi.Id, NumberValue = 26000 });
        db.Products.AddRange(alpha, beta, k1, k2, hiddenKb, kbHiddenCat, m1);
        await db.SaveChangesAsync();

        // Một nguồn tồn: dòng cấp sản phẩm cho hàng không biến thể, một dòng cho mỗi biến thể
        Inventory Inv(int productId, int? variantId, int qty) => new()
        {
            ProductId = productId, VariantId = variantId, CurrentStock = qty, MinimumStock = 1, ReorderPoint = 2,
            Status = qty > 0 ? InventoryStatus.InStock : InventoryStatus.OutOfStock, LastUpdated = now,
        };
        db.Inventories.AddRange(
            Inv(alpha.Id, null, 5), Inv(beta.Id, null, 2), Inv(k1.Id, k1v.Id, 1), Inv(k2.Id, k2r.Id, 3), Inv(k2.Id, k2b.Id, 0),
            Inv(hiddenKb.Id, null, 9), Inv(kbHiddenCat.Id, null, 9), Inv(m1.Id, null, 10));
        await db.SaveChangesAsync();

        Ids.UserId = user.Id; Ids.AdminId = admin.Id; Ids.AddressId = address.Id;
        Ids.LaptopAlpha = alpha.Id; Ids.LaptopBeta = beta.Id; Ids.KeyboardK1 = k1.Id; Ids.KeyboardK2 = k2.Id;
        Ids.HiddenKeyboard = hiddenKb.Id; Ids.KeyboardInHiddenCategory = kbHiddenCat.Id; Ids.MouseM1 = m1.Id;
        Ids.K1Variant = k1v.Id; Ids.K2Red = k2r.Id; Ids.K2Brown = k2b.Id;
        Ids.KeyboardRootCategory = catKeyboard.Id; Ids.KeyboardChildCategory = catKeyboardMech.Id;
        Ids.MouseCategory = catMouse.Id; Ids.LaptopCategory = catLaptop.Id;
    }
}

[CollectionDefinition(Name)]
public sealed class DbCollection : ICollectionFixture<TestDb>
{
    public const string Name = "LocalDB";
}
