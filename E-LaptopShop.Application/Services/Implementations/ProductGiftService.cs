using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;

namespace E_LaptopShop.Application.Services.Implementations
{
    public class ProductGiftService : IProductGiftService
    {
        private readonly IProductGiftRepository _giftRepo;
        private readonly IProductRepository _productRepo;

        public ProductGiftService(
            IProductGiftRepository giftRepo,
            IProductRepository productRepo)
        {
            _giftRepo = giftRepo;
            _productRepo = productRepo;
        }

        public async Task<IEnumerable<ProductGiftDto>> GetByProductIdAsync(int productId, CancellationToken ct = default)
        {
            var items = await _giftRepo.GetByProductIdAsync(productId, ct);
            return items.Select(Map);
        }

        public async Task<ProductGiftDto> AddAsync(AddProductGiftDto dto, string? createdBy, CancellationToken ct = default)
        {
            // Business rules
            if (dto.ProductId <= 0 || dto.GiftProductId <= 0)
                throw new ArgumentException("ProductId và GiftProductId bắt buộc");
            if (dto.ProductId == dto.GiftProductId)
                throw new InvalidOperationException("Sản phẩm không thể là quà tặng của chính nó");

            // Product chính phải tồn tại
            var mainProduct = await _productRepo.GetByIdAsync(dto.ProductId, ct);
            if (mainProduct == null)
                throw new KeyNotFoundException($"Sản phẩm {dto.ProductId} không tồn tại");

            // Product quà phải tồn tại
            var giftProduct = await _productRepo.GetByIdAsync(dto.GiftProductId, ct);
            if (giftProduct == null)
                throw new KeyNotFoundException($"Sản phẩm quà tặng {dto.GiftProductId} không tồn tại");

            // Không cho map trùng
            if (await _giftRepo.ExistsAsync(dto.ProductId, dto.GiftProductId, ct))
                throw new InvalidOperationException("Quà tặng này đã được gán cho sản phẩm");

            var entity = await _giftRepo.AddAsync(new ProductGift
            {
                ProductId     = dto.ProductId,
                GiftProductId = dto.GiftProductId,
                Quantity      = dto.Quantity <= 0 ? 1 : dto.Quantity,
                GiftPrice     = dto.GiftPrice < 0 ? 0 : dto.GiftPrice,
                Note          = dto.Note,
                IsActive      = dto.IsActive,
                CreatedAt     = DateTime.UtcNow,
                CreatedBy     = createdBy,
            }, ct);

            // Load lại để có nav GiftProduct & images
            var fresh = await _giftRepo.GetByIdAsync(entity.Id, ct);
            return Map(fresh ?? entity);
        }

        public Task<int> DeleteAsync(int id, CancellationToken ct = default)
            => _giftRepo.DeleteAsync(id, ct);

        // ─── Mapper ───────────────────────────────────────────────────────────
        private static ProductGiftDto Map(ProductGift g) => new()
        {
            Id                = g.Id,
            ProductId         = g.ProductId,
            GiftProductId     = g.GiftProductId.GetValueOrDefault(),
            GiftProductName   = g.GiftProduct?.Name ?? $"Product#{g.GiftProductId}",
            GiftProductSlug   = g.GiftProduct?.Slug,
            GiftImageUrl      = g.GiftProduct?.ProductImages?
                .Where(i => i.IsActive)
                .OrderByDescending(i => i.IsMain)
                .ThenBy(i => i.DisplayOrder)
                .Select(i => i.ImageUrl)
                .FirstOrDefault(),
            GiftOriginalPrice = g.GiftProduct?.Price ?? 0m,
            Quantity          = g.Quantity,
            GiftPrice         = g.GiftPrice,
            Note              = g.Note,
            IsActive          = g.IsActive,
        };
    }
}
