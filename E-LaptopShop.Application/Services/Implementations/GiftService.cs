using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Implementations
{
    public sealed class GiftService : IGiftService
    {
        private readonly IGiftRepository      _repo;
        private readonly ILogger<GiftService> _logger;

        public GiftService(IGiftRepository repo, ILogger<GiftService> logger)
        {
            _repo   = repo;
            _logger = logger;
        }

        // ── Catalog ───────────────────────────────────────────────────────────

        public async Task<IEnumerable<GiftDto>> GetAllAsync(bool activeOnly, CancellationToken ct = default)
        {
            var list = await _repo.GetAllAsync(activeOnly, ct);
            return list.Select(ToDto);
        }

        public async Task<GiftDto?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var g = await _repo.GetByIdAsync(id, ct);
            return g is null ? null : ToDto(g);
        }

        public async Task<GiftDto> CreateAsync(UpsertGiftDto dto, string createdBy, CancellationToken ct = default)
        {
            Validate(dto);
            var entity = new Gift
            {
                Name         = dto.Name.Trim(),
                Description  = dto.Description?.Trim(),
                ThumbnailUrl = dto.ThumbnailUrl?.Trim(),
                Stock        = dto.Stock,
                IsActive     = dto.IsActive,
                CreatedBy    = createdBy,
            };
            var created = await _repo.CreateAsync(entity, ct);
            _logger.LogInformation("[Gift] Created Id={Id} Name={Name}", created.Id, created.Name);
            return ToDto(created);
        }

        public async Task<GiftDto> UpdateAsync(int id, UpsertGiftDto dto, CancellationToken ct = default)
        {
            Validate(dto);
            var entity = await _repo.GetByIdAsync(id, ct)
                ?? throw new NotFoundException(nameof(Gift), id);

            entity.Name         = dto.Name.Trim();
            entity.Description  = dto.Description?.Trim();
            entity.ThumbnailUrl = dto.ThumbnailUrl?.Trim();
            entity.Stock        = dto.Stock;
            entity.IsActive     = dto.IsActive;

            var updated = await _repo.UpdateAsync(entity, ct);
            return ToDto(updated);
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            await _repo.DeleteAsync(id, ct);
            _logger.LogInformation("[Gift] Deleted Id={Id}", id);
        }

        // ── ProductGifts ──────────────────────────────────────────────────────

        public async Task<IEnumerable<ProductGiftItemDto>> GetProductGiftsAsync(int productId, CancellationToken ct = default)
        {
            var list = await _repo.GetProductGiftsAsync(productId, ct);
            return list.Select(pg => new ProductGiftItemDto
            {
                Id           = pg.Id,
                ProductId    = pg.ProductId,
                GiftId       = pg.GiftId ?? 0,
                GiftName     = pg.Gift?.Name ?? string.Empty,
                GiftImageUrl = pg.Gift?.ThumbnailUrl,
                Stock        = pg.Gift?.Stock ?? 0,
                Quantity     = pg.Quantity,
                GiftPrice    = pg.GiftPrice,
                Note         = pg.Note,
                IsActive     = pg.IsActive,
            });
        }

        public Task AddProductGiftAsync(int productId, int giftId, int quantity, decimal price, string? note, CancellationToken ct = default)
            => _repo.AddProductGiftAsync(productId, giftId, quantity, price, note, ct);

        public Task RemoveProductGiftAsync(int id, CancellationToken ct = default)
            => _repo.RemoveProductGiftAsync(id, ct);

        // ── Stats ─────────────────────────────────────────────────────────────

        public async Task<GiftStatsDto> GetStatsAsync(int year, CancellationToken ct = default)
        {
            var (total, active, lowStock, totalDist) = await _repo.GetCatalogCountsAsync(ct);

            // Monthly (last 12 months)
            var now   = DateTime.UtcNow;
            var from  = now.AddMonths(-11).Date;
            var monthly = (await _repo.GetMonthlyDistributionAsync(from, ct))
                .ToDictionary(r => (r.Year, r.Month), r => r.Quantity);

            var byMonth = Enumerable.Range(0, 12)
                .Select(i => now.AddMonths(-11 + i))
                .Select(m => new GiftStatPoint
                {
                    Label    = m.ToString("MMM yyyy"),
                    Quantity = monthly.GetValueOrDefault((m.Year, m.Month), 0),
                })
                .ToList();

            // Quarterly
            var quarterly = (await _repo.GetQuarterlyDistributionAsync(year, ct))
                .ToDictionary(r => r.Quarter, r => r.Quantity);

            var byQuarter = Enumerable.Range(1, 4)
                .Select(q => new GiftStatPoint
                {
                    Label    = $"Q{q} {year}",
                    Quantity = quarterly.GetValueOrDefault(q, 0),
                })
                .ToList();

            // Top 5
            var topRaw  = await _repo.GetTopGiftsAsync(year, 5, ct);
            var topGifts = topRaw.Select(r => new GiftTopItem
            {
                GiftId      = r.GiftId,
                Name        = r.Name,
                ImageUrl    = r.ImageUrl,
                Distributed = r.Distributed,
            }).ToList();

            return new GiftStatsDto
            {
                TotalGifts       = total,
                ActiveGifts      = active,
                TotalDistributed = totalDist,
                LowStock         = lowStock,
                ByMonth          = byMonth,
                ByQuarter        = byQuarter,
                TopGifts         = topGifts,
            };
        }

        // ── Private ───────────────────────────────────────────────────────────

        private static GiftDto ToDto(Gift g) => new()
        {
            Id               = g.Id,
            Name             = g.Name,
            Description      = g.Description,
            ThumbnailUrl     = g.ThumbnailUrl,
            Stock            = g.Stock,
            TotalDistributed = g.TotalDistributed,
            IsActive         = g.IsActive,
            CreatedAt        = g.CreatedAt,
            CreatedBy        = g.CreatedBy,
        };

        private static void Validate(UpsertGiftDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("Tên quà tặng không được trống");
            if (dto.Stock < 0)
                throw new ArgumentException("Số lượng tồn kho không hợp lệ");
        }
    }
}
