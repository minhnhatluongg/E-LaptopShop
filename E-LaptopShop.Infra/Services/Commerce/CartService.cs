using AutoMapper;
using E_LaptopShop.Application.Common.Catalog;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Services.Commerce
{
    /// <summary>
    /// Giỏ hàng theo đơn vị bán. Cùng sản phẩm + biến thể thì gộp số lượng; hai biến thể khác nhau là hai dòng.
    /// Giá trong giỏ chỉ là bản lưu tạm — luôn làm mới từ server khi đọc và khi đặt hàng.
    /// </summary>
    public sealed class CartService : ICartService
    {
        private const int MaxLineQuantity = 999;
        private readonly ApplicationDbContext _db;
        private readonly ISellableUnitResolver _resolver;
        private readonly IMapper _mapper;

        public CartService(ApplicationDbContext db, ISellableUnitResolver resolver, IMapper mapper)
        {
            _db = db; _resolver = resolver; _mapper = mapper;
        }

        public async Task<ShoppingCartItemDto> AddAsync(int userId, int productId, int? variantId, int quantity, CancellationToken ct = default)
        {
            if (quantity < 1 || quantity > MaxLineQuantity)
                throw new ValidationException($"Số lượng phải từ 1 đến {MaxLineQuantity}.");
            var unit = await _resolver.ResolveAsync(productId, variantId, ct);
            var cart = await GetOrCreateCartAsync(userId, ct);
            var line = await FindLineAsync(cart.Id, unit, allowLegacy: variantId == null, ct);
            var newQty = (line?.Quantity ?? 0) + quantity;
            if (newQty > unit.Available)
                throw new ConflictException(unit.Available <= 0
                        ? $"\"{unit.ProductName}\" đã hết hàng."
                        : $"\"{unit.ProductName}\" chỉ còn {unit.Available} sản phẩm (giỏ đang có {line?.Quantity ?? 0}).",
                    new { unit.ProductId, unit.VariantId, unit.Available }, "OUT_OF_STOCK");

            line = await UpsertLineAsync(cart, line, unit, newQty, ct);
            await RecalculateTotalAsync(cart.Id, ct);
            return await ToItemDtoAsync(line.Id, ct);
        }

        public async Task<ShoppingCartItemDto?> SetQuantityAsync(int userId, int itemId, int quantity, CancellationToken ct = default)
        {
            var line = await _db.ShoppingCartItems.Include(i => i.ShoppingCart).FirstOrDefaultAsync(i => i.Id == itemId, ct)
                       ?? throw new KeyNotFoundException($"Cart item with ID {itemId} not found.");
            if (line.ShoppingCart.UserId != userId)
                throw new UnauthorizedAccessException("You don't have permission to update this cart item.");

            if (quantity <= 0)
            {
                _db.ShoppingCartItems.Remove(line);
                await _db.SaveChangesAsync(ct);
                await RecalculateTotalAsync(line.ShoppingCartId, ct);
                return null;
            }
            if (quantity > MaxLineQuantity)
                throw new ValidationException($"Số lượng phải từ 1 đến {MaxLineQuantity}.");

            var unit = await _resolver.ResolveAsync(line.ProductId, line.VariantId, ct);
            // Chỉ chặn khi tăng: giảm số lượng luôn được phép để khách tự sửa giỏ vượt tồn
            if (quantity > line.Quantity && quantity > unit.Available)
                throw new ConflictException(unit.Available <= 0
                        ? $"\"{unit.ProductName}\" đã hết hàng."
                        : $"\"{unit.ProductName}\" chỉ còn {unit.Available} sản phẩm.",
                    new { unit.ProductId, unit.VariantId, unit.Available }, "OUT_OF_STOCK");

            line.Quantity = quantity;
            line.UnitPrice = unit.FinalPrice;
            // Dòng cũ chưa có biến thể nhưng sản phẩm có đúng một phiên bản bán → gắn biến thể đó
            if (line.VariantId == null && unit.VariantId is int uv
                && !await _db.ShoppingCartItems.AnyAsync(i => i.ShoppingCartId == line.ShoppingCartId && i.VariantId == uv, ct))
                line.VariantId = uv;
            line.ShoppingCart.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await RecalculateTotalAsync(line.ShoppingCartId, ct);
            return await ToItemDtoAsync(line.Id, ct);
        }

        public async Task<CartMergeResultDto> MergeAsync(int userId, IEnumerable<CartLineInput> lines, CancellationToken ct = default)
        {
            var input = (lines ?? Enumerable.Empty<CartLineInput>())
                .Where(l => l != null && l.ProductId > 0)
                .GroupBy(l => (l.ProductId, l.VariantId))
                .Select(g => new CartLineInput { ProductId = g.Key.ProductId, VariantId = g.Key.VariantId, Quantity = g.Sum(x => Math.Max(x.Quantity, 0)) })
                .Where(l => l.Quantity > 0)
                .Take(100)
                .ToList();
            var result = new CartMergeResultDto();
            var resolved = await _resolver.TryResolveManyAsync(input.Select(l => (l.ProductId, l.VariantId)), ct);
            var cart = await GetOrCreateCartAsync(userId, ct);

            foreach (var l in input)
            {
                var r = resolved[(l.ProductId, l.VariantId)];
                if (r.Unit == null)
                {
                    result.Issues.Add(new CartMergeIssueDto { ProductId = l.ProductId, VariantId = l.VariantId, RequestedQuantity = l.Quantity, Reason = r.Error ?? "Không bán được." });
                    continue;
                }
                var line = await FindLineAsync(cart.Id, r.Unit, allowLegacy: l.VariantId == null, ct);
                var wanted = Math.Min((line?.Quantity ?? 0) + l.Quantity, MaxLineQuantity);
                var accepted = Math.Min(wanted, r.Unit.Available);
                if (accepted < wanted)
                    result.Issues.Add(new CartMergeIssueDto
                    {
                        ProductId = l.ProductId, VariantId = r.Unit.VariantId, RequestedQuantity = l.Quantity,
                        AcceptedQuantity = Math.Max(accepted - (line?.Quantity ?? 0), 0),
                        Reason = r.Unit.Available <= 0 ? "Hết hàng." : $"Chỉ còn {r.Unit.Available} sản phẩm.",
                    });
                if (accepted <= 0 || accepted == line?.Quantity) continue;
                await UpsertLineAsync(cart, line, r.Unit, accepted, ct);
            }
            await RecalculateTotalAsync(cart.Id, ct);

            var full = await _db.ShoppingCarts.AsNoTracking()
                .Include(c => c.Items).ThenInclude(i => i.Product).ThenInclude(p => p.ProductImages).ThenInclude(pi => pi.SysFile)
                .FirstAsync(c => c.Id == cart.Id, ct);
            result.Cart = _mapper.Map<ShoppingCartDto>(full);
            await EnrichAsync(result.Cart, ct);
            return result;
        }

        public async Task EnrichAsync(ShoppingCartDto cart, CancellationToken ct = default)
        {
            if (cart?.Items == null || cart.Items.Count == 0) return;
            var lineIds = cart.Items.Select(i => i.Id).ToList();
            var variantOf = await _db.ShoppingCartItems.AsNoTracking()
                .Where(i => lineIds.Contains(i.Id))
                .Select(i => new { i.Id, i.VariantId, i.UnitPrice })
                .ToDictionaryAsync(i => i.Id, ct);
            var resolved = await _resolver.TryResolveManyAsync(
                cart.Items.Select(i => (i.ProductId, variantOf.TryGetValue(i.Id, out var v) ? v.VariantId : null)), ct);

            var priceChanges = new Dictionary<int, decimal>();
            foreach (var item in cart.Items)
            {
                var stored = variantOf.TryGetValue(item.Id, out var s) ? s : null;
                var r = resolved[(item.ProductId, stored?.VariantId)];
                item.VariantId = stored?.VariantId;
                if (r.Unit is { } u)
                {
                    item.VariantId = u.VariantId;
                    item.VariantName = u.VariantName;
                    item.Sku = u.Sku;
                    item.GroupCode = u.GroupCode;
                    item.ProductName = u.ProductName;
                    if (!string.IsNullOrEmpty(u.ImageUrl)) item.ProductImageUrl = u.ImageUrl;
                    item.ListPrice = u.ListPrice;
                    item.UnitPrice = u.FinalPrice;
                    item.DiscountPercent = CatalogPricing.DisplayDiscountPercent(u.ListPrice, u.FinalPrice);
                    item.AvailableQuantity = u.Available;
                    item.IsInStock = u.Available > 0;
                    item.IsAvailable = u.Available >= item.Quantity;
                    item.UnavailableReason = item.IsAvailable ? null
                        : u.Available <= 0 ? "Hết hàng." : $"Chỉ còn {u.Available} sản phẩm.";
                    if (stored != null && stored.UnitPrice != u.FinalPrice) priceChanges[item.Id] = u.FinalPrice;
                }
                else
                {
                    item.IsAvailable = false;
                    item.IsInStock = false;
                    item.AvailableQuantity = 0;
                    item.UnavailableReason = r.Error;
                }
                item.TotalPrice = item.UnitPrice * item.Quantity;
            }
            cart.TotalAmount = cart.Items.Where(i => i.IsAvailable).Sum(i => i.TotalPrice);
            cart.TotalItems = cart.Items.Sum(i => i.Quantity);

            // Lưu lại đơn giá mới để các API tóm tắt cũ (summary/count) khớp với giá hiện tại
            if (priceChanges.Count > 0)
            {
                foreach (var (id, price) in priceChanges)
                    await _db.ShoppingCartItems.Where(i => i.Id == id)
                        .ExecuteUpdateAsync(x => x.SetProperty(i => i.UnitPrice, price), ct);
                await RecalculateTotalAsync(cart.Id, ct);
            }
        }

        // ─────────────────────────────────────────────────────────────── Helpers

        private async Task<ShoppingCart> GetOrCreateCartAsync(int userId, CancellationToken ct)
        {
            var cart = await _db.ShoppingCarts.FirstOrDefaultAsync(c => c.UserId == userId, ct);
            if (cart != null) return cart;
            cart = new ShoppingCart { UserId = userId, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            _db.ShoppingCarts.Add(cart);
            await _db.SaveChangesAsync(ct);
            return cart;
        }

        /// <summary>
        /// Dòng đang có của đơn vị bán. allowLegacy: khi khách không chọn biến thể cụ thể, dòng cũ (VariantId null)
        /// của cùng sản phẩm được coi là cùng đơn vị (sản phẩm có một phiên bản bán / phiên bản mặc định) và được gắn biến thể.
        /// </summary>
        private async Task<ShoppingCartItem?> FindLineAsync(int cartId, SellableUnit unit, bool allowLegacy, CancellationToken ct)
        {
            if (unit.VariantId is not int vid)
                return await _db.ShoppingCartItems.FirstOrDefaultAsync(i => i.ShoppingCartId == cartId && i.ProductId == unit.ProductId && i.VariantId == null, ct);
            var exact = await _db.ShoppingCartItems.FirstOrDefaultAsync(i => i.ShoppingCartId == cartId && i.VariantId == vid, ct);
            if (exact != null || !allowLegacy) return exact;
            var legacy = await _db.ShoppingCartItems.FirstOrDefaultAsync(i => i.ShoppingCartId == cartId && i.ProductId == unit.ProductId && i.VariantId == null, ct);
            if (legacy != null) legacy.VariantId = vid;
            return legacy;
        }

        private async Task<ShoppingCartItem> UpsertLineAsync(ShoppingCart cart, ShoppingCartItem? line, SellableUnit unit, int quantity, CancellationToken ct)
        {
            if (line == null)
            {
                line = new ShoppingCartItem
                {
                    ShoppingCartId = cart.Id, ProductId = unit.ProductId, VariantId = unit.VariantId,
                    Quantity = quantity, UnitPrice = unit.FinalPrice, AddedAt = DateTime.UtcNow,
                };
                _db.ShoppingCartItems.Add(line);
            }
            else
            {
                line.Quantity = quantity;
                line.UnitPrice = unit.FinalPrice;
            }
            cart.UpdatedAt = DateTime.UtcNow;
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Hai yêu cầu thêm cùng lúc: dòng đã được tạo bởi yêu cầu kia → cộng dồn vào dòng đó
                _db.ChangeTracker.Clear();
                var existing = await FindLineAsync(cart.Id, unit, allowLegacy: false, ct)
                               ?? throw new ConflictException("Giỏ hàng vừa thay đổi, vui lòng thử lại.");
                existing.Quantity = Math.Min(existing.Quantity + quantity, Math.Min(unit.Available, MaxLineQuantity));
                existing.UnitPrice = unit.FinalPrice;
                await _db.SaveChangesAsync(ct);
                line = existing;
            }
            return line;
        }

        private async Task RecalculateTotalAsync(int cartId, CancellationToken ct)
        {
            var total = await _db.ShoppingCartItems.Where(i => i.ShoppingCartId == cartId).SumAsync(i => (decimal?)(i.UnitPrice * i.Quantity), ct) ?? 0m;
            await _db.ShoppingCarts.Where(c => c.Id == cartId)
                .ExecuteUpdateAsync(x => x.SetProperty(c => c.TotalAmount, total).SetProperty(c => c.UpdatedAt, DateTime.UtcNow), ct);
        }

        private async Task<ShoppingCartItemDto> ToItemDtoAsync(int lineId, CancellationToken ct)
        {
            var entity = await _db.ShoppingCartItems.AsNoTracking()
                .Include(i => i.Product).ThenInclude(p => p.ProductImages).ThenInclude(pi => pi.SysFile)
                .FirstAsync(i => i.Id == lineId, ct);
            var dto = _mapper.Map<ShoppingCartItemDto>(entity);
            var wrapper = new ShoppingCartDto { Id = entity.ShoppingCartId, Items = new List<ShoppingCartItemDto> { dto } };
            await EnrichAsync(wrapper, ct);
            return dto;
        }
    }
}
