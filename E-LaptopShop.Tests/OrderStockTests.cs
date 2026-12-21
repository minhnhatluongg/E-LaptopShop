using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace E_LaptopShop.Tests;

/// <summary>Đặt hàng, tồn kho, giỏ — chạy thật trên LocalDB (không cổng thanh toán, chỉ COD).</summary>
[Collection(DbCollection.Name)]
public class OrderStockTests
{
    private readonly TestDb _db;
    public OrderStockTests(TestDb db) => _db = db;

    private async Task<T> Placement<T>(Func<IOrderPlacementService, Task<T>> f)
    {
        await using var scope = _db.Scope();
        return await f(scope.ServiceProvider.GetRequiredService<IOrderPlacementService>());
    }

    private async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> f)
    {
        await using var scope = _db.Scope();
        return await f(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static OrderPlacementRequest Guest(int productId, int? variantId, int qty, string? key = null) => new()
    {
        UserId = null,
        Lines = new[] { new OrderPlacementLine { ProductId = productId, VariantId = variantId, Quantity = qty } },
        PaymentMethod = "COD",
        Notes = "GUEST_INFO={\"email\":\"guest.test@example.com\"}",
        IdempotencyKey = key,
    };

    private Task<(int Product, int? Variant, int? InStock, int? VariantStock)> StockOf(int productId, int? variantId) => Db(async db =>
    {
        var inv = await db.Inventories.AsNoTracking().SingleAsync(i => i.ProductId == productId && i.VariantId == variantId);
        var p = await db.Products.AsNoTracking().SingleAsync(x => x.Id == productId);
        int? vs = variantId == null ? null : (await db.ProductVariants.AsNoTracking().SingleAsync(v => v.Id == variantId)).StockQuantity;
        return (inv.CurrentStock, variantId, p.InStock, vs);
    });

    [Fact]
    public async Task TwoOrdersRaceForLastUnit_ExactlyOneWins_NoNegativeStock()
    {
        Assert.Equal(1, (await StockOf(_db.Ids.KeyboardK1, _db.Ids.K1Variant)).Product);

        async Task<object> Attempt()
        {
            try { return await Placement(s => s.PlaceAsync(Guest(_db.Ids.KeyboardK1, null, 1))); }
            catch (Exception ex) { return ex; }
        }
        var results = await Task.WhenAll(Attempt(), Attempt(), Attempt());

        var won = results.OfType<OrderPlacementResult>().ToList();
        Assert.Single(won);
        Assert.All(results.OfType<Exception>(), ex =>
        {
            var c = Assert.IsType<ConflictException>(ex);
            Assert.Contains(c.ErrorCode, new[] { "OUT_OF_STOCK", "DEADLOCK" });
        });

        var after = await StockOf(_db.Ids.KeyboardK1, _db.Ids.K1Variant);
        Assert.Equal(0, after.Product);
        Assert.Equal(0, after.VariantStock);
        Assert.Equal(0, after.InStock);

        // Snapshot đúng biến thể mặc định và đúng giá bán (không giảm hai lần)
        var item = await Db(db => db.OrderItems.AsNoTracking().SingleAsync(i => i.OrderId == won[0].OrderId));
        Assert.Equal(_db.Ids.K1Variant, item.VariantId);
        Assert.Equal(1_290_000m, item.UnitPrice);
        Assert.Equal(1_590_000m, item.ListPrice);
        Assert.Equal("Bàn phím cơ Gear K1", item.ProductName);
        Assert.Equal("Mặc định", item.VariantName);
    }

    [Fact]
    public async Task VariantRequired_WhenSeveralVariantsAndNoDefault()
    {
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Placement(s => s.PlaceAsync(Guest(_db.Ids.KeyboardK2, null, 1))));
        Assert.Contains("phiên bản", ex.Message);
    }

    [Fact]
    public async Task InvalidVariant_OfAnotherProduct_IsRejected() =>
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Placement(s => s.PlaceAsync(Guest(_db.Ids.KeyboardK2, _db.Ids.K1Variant, 1))));

    [Fact]
    public async Task OutOfStockVariant_IsRejected()
    {
        var ex = await Assert.ThrowsAnyAsync<AppException>(() =>
            Placement(s => s.PlaceAsync(Guest(_db.Ids.KeyboardK2, _db.Ids.K2Brown, 1))));
        Assert.True(ex is ConflictException or BusinessRuleException);
    }

    [Fact]
    public async Task HiddenProduct_IsNotPurchasable()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Placement(s => s.PlaceAsync(Guest(_db.Ids.HiddenKeyboard, null, 1))));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Placement(s => s.PlaceAsync(Guest(_db.Ids.KeyboardInHiddenCategory, null, 1))));
    }

    [Fact]
    public async Task IdempotencyKey_ReplaysWithoutDeductingTwice()
    {
        var before = (await StockOf(_db.Ids.MouseM1, null)).Product;
        var key = "test-idem-" + Guid.NewGuid().ToString("N")[..12];
        var a = await Placement(s => s.PlaceAsync(Guest(_db.Ids.MouseM1, null, 2, key)));
        var b = await Placement(s => s.PlaceAsync(Guest(_db.Ids.MouseM1, null, 2, key)));
        Assert.False(a.Replayed);
        Assert.True(b.Replayed);
        Assert.Equal(a.OrderId, b.OrderId);
        Assert.Equal(before - 2, (await StockOf(_db.Ids.MouseM1, null)).Product);
    }

    [Fact]
    public async Task CancelTwiceConcurrently_RestocksOnce()
    {
        var before = await StockOf(_db.Ids.LaptopBeta, null);
        var placed = await Placement(s => s.PlaceAsync(Guest(_db.Ids.LaptopBeta, null, 2)));
        Assert.Equal(before.Product - 2, (await StockOf(_db.Ids.LaptopBeta, null)).Product);

        Task<bool> Cancel() => Placement(s => s.CancelAndReleaseAsync(placed.OrderId, new[] { "Pending", "Confirmed" },
            "test", "Cancelled: test", "Hoàn kho do hủy đơn (test)", "test"));
        var outcomes = await Task.WhenAll(Cancel(), Cancel());
        Assert.Equal(1, outcomes.Count(x => x));

        // Gọi hoàn kho thêm lần nữa không cộng thêm
        var again = await Placement(s => s.ReleaseOrderStockAsync(placed.OrderId, "retry", "test"));
        Assert.Equal(0, again);

        var after = await StockOf(_db.Ids.LaptopBeta, null);
        Assert.Equal(before.Product, after.Product);
        Assert.Equal(before.InStock, after.InStock);
        var status = await Db(db => db.Orders.AsNoTracking().Where(o => o.Id == placed.OrderId).Select(o => o.Status).SingleAsync());
        Assert.Equal("Cancelled", status);
    }

    [Fact]
    public async Task Cart_LegacyLine_Variants_Merge_And_MemberCheckout()
    {
        await using var scope = _db.Scope();
        var sp = scope.ServiceProvider;
        var cart = sp.GetRequiredService<ICartService>();
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var uid = _db.Ids.UserId;

        // Sản phẩm nhiều biến thể mà không chọn → bắt chọn phiên bản
        await Assert.ThrowsAsync<BusinessRuleException>(() => cart.AddAsync(uid, _db.Ids.KeyboardK2, null, 1));
        // Vượt tồn → 409
        await Assert.ThrowsAsync<ConflictException>(() => cart.AddAsync(uid, _db.Ids.KeyboardK2, _db.Ids.K2Red, 50));

        var line = await cart.AddAsync(uid, _db.Ids.KeyboardK2, _db.Ids.K2Red, 1);
        Assert.Equal(_db.Ids.K2Red, line.VariantId);
        Assert.Equal(990_000m, line.UnitPrice);

        // Dòng giỏ kiểu cũ (không VariantId, đơn giá cũ sai) vẫn đọc được và được làm mới giá
        var sc = await db.ShoppingCarts.SingleAsync(c => c.UserId == uid);
        db.ShoppingCartItems.Add(new ShoppingCartItem
        {
            ShoppingCartId = sc.Id, ProductId = _db.Ids.LaptopAlpha, Quantity = 1, UnitPrice = 1m, AddedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Gộp giỏ khách (localStorage) vào giỏ tài khoản: dòng hỏng được báo lại, không làm hỏng cả giỏ
        var merged = await cart.MergeAsync(uid, new[]
        {
            new CartLineInput { ProductId = _db.Ids.KeyboardK2, VariantId = _db.Ids.K2Red, Quantity = 1 },
            new CartLineInput { ProductId = _db.Ids.HiddenKeyboard, Quantity = 1 },
            new CartLineInput { ProductId = _db.Ids.KeyboardK2, VariantId = _db.Ids.K2Brown, Quantity = 1 },
        });
        Assert.Contains(merged.Issues, i => i.ProductId == _db.Ids.HiddenKeyboard);
        Assert.Contains(merged.Issues, i => i.VariantId == _db.Ids.K2Brown);

        var dto = new ShoppingCartDto
        {
            Id = sc.Id, UserId = uid,
            Items = await db.ShoppingCartItems.AsNoTracking().Where(i => i.ShoppingCartId == sc.Id)
                .Select(i => new ShoppingCartItemDto { Id = i.Id, ProductId = i.ProductId, VariantId = i.VariantId, Quantity = i.Quantity, UnitPrice = i.UnitPrice })
                .ToListAsync(),
        };
        await cart.EnrichAsync(dto);
        var legacy = dto.Items.Single(i => i.ProductId == _db.Ids.LaptopAlpha);
        Assert.Equal(18_000_000m, legacy.UnitPrice);
        Assert.True(legacy.IsAvailable);
        Assert.Equal(2, dto.Items.Single(i => i.VariantId == _db.Ids.K2Red).Quantity);

        // Thanh toán từ giỏ: giá/tồn do server tính, giỏ được làm trống
        var alphaBefore = await StockOf(_db.Ids.LaptopAlpha, null);
        var redBefore = await StockOf(_db.Ids.KeyboardK2, _db.Ids.K2Red);
        var placement = sp.GetRequiredService<IOrderPlacementService>();
        var r = await placement.PlaceAsync(new OrderPlacementRequest { UserId = uid, FromCart = true, PaymentMethod = "COD" });

        var order = await db.Orders.AsNoTracking().Include(o => o.OrderItems).SingleAsync(o => o.Id == r.OrderId);
        Assert.Equal(18_000_000m + 2 * 990_000m, order.SubTotal);
        Assert.Equal(order.SubTotal * 0.1m, order.TaxAmount);
        Assert.Equal(2, order.OrderItems.Count);
        Assert.False(await db.ShoppingCartItems.AnyAsync(i => i.ShoppingCartId == sc.Id));
        Assert.Equal(alphaBefore.Product - 1, (await StockOf(_db.Ids.LaptopAlpha, null)).Product);
        var redAfter = await StockOf(_db.Ids.KeyboardK2, _db.Ids.K2Red);
        Assert.Equal(redBefore.Product - 2, redAfter.Product);
        Assert.Equal(redAfter.Product, redAfter.VariantStock);
        Assert.Equal(redAfter.Product, redAfter.InStock); // biến thể Brown = 0
    }
}
