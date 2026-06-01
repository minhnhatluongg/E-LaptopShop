using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Infra.Repositories
{
    public class GiftRepository : IGiftRepository
    {
        private readonly ApplicationDbContext _ctx;
        public GiftRepository(ApplicationDbContext ctx) => _ctx = ctx;

        // ── Catalog CRUD ──────────────────────────────────────────────────────

        public async Task<IEnumerable<Gift>> GetAllAsync(bool activeOnly = false, CancellationToken ct = default)
        {
            var q = _ctx.Gifts.AsNoTracking().AsQueryable();
            if (activeOnly) q = q.Where(g => g.IsActive);
            return await q.OrderBy(g => g.Name).ToListAsync(ct);
        }

        public async Task<Gift?> GetByIdAsync(int id, CancellationToken ct = default)
            => await _ctx.Gifts.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id, ct);

        public async Task<Gift> CreateAsync(Gift gift, CancellationToken ct = default)
        {
            gift.CreatedAt = DateTime.UtcNow;
            await _ctx.Gifts.AddAsync(gift, ct);
            await _ctx.SaveChangesAsync(ct);
            return gift;
        }

        public async Task<Gift> UpdateAsync(Gift gift, CancellationToken ct = default)
        {
            gift.UpdatedAt = DateTime.UtcNow;
            _ctx.Gifts.Update(gift);
            await _ctx.SaveChangesAsync(ct);
            return gift;
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            var g = await _ctx.Gifts.FindAsync(new object[] { id }, ct);
            if (g != null) { _ctx.Gifts.Remove(g); await _ctx.SaveChangesAsync(ct); }
        }

        // ── ProductGifts ──────────────────────────────────────────────────────

        public async Task<IEnumerable<ProductGift>> GetProductGiftsAsync(int productId, CancellationToken ct = default)
            => await _ctx.Set<ProductGift>()
                .AsNoTracking()
                .Include(pg => pg.Gift)
                .Where(pg => pg.ProductId == productId && pg.IsActive && pg.GiftId != null)
                .ToListAsync(ct);

        public async Task<IEnumerable<ProductGift>> GetByGiftIdAsync(int giftId, CancellationToken ct = default)
            => await _ctx.Set<ProductGift>()
                .AsNoTracking()
                .Where(pg => pg.GiftId == giftId)
                .ToListAsync(ct);

        public async Task AddProductGiftAsync(int productId, int giftId, int quantity, decimal price, string? note, CancellationToken ct = default)
        {
            var entity = new ProductGift
            {
                ProductId  = productId,
                GiftId     = giftId,
                Quantity   = quantity,
                GiftPrice  = price,
                Note       = note,
                IsActive   = true,
                CreatedAt  = DateTime.UtcNow,
            };
            await _ctx.Set<ProductGift>().AddAsync(entity, ct);
            await _ctx.SaveChangesAsync(ct);
        }

        public async Task RemoveProductGiftAsync(int id, CancellationToken ct = default)
        {
            var pg = await _ctx.Set<ProductGift>().FindAsync(new object[] { id }, ct);
            if (pg != null) { _ctx.Set<ProductGift>().Remove(pg); await _ctx.SaveChangesAsync(ct); }
        }

        public async Task<bool> ProductHasGiftsAsync(int productId, CancellationToken ct = default)
            => await _ctx.Set<ProductGift>()
                .AnyAsync(pg => pg.ProductId == productId && pg.IsActive && pg.GiftId != null, ct);

        // ── Stats ─────────────────────────────────────────────────────────────

        public async Task<(int Total, int Active, int LowStock, int TotalDistributed)> GetCatalogCountsAsync(CancellationToken ct = default)
        {
            var total   = await _ctx.Gifts.CountAsync(ct);
            var active  = await _ctx.Gifts.CountAsync(g => g.IsActive, ct);
            var low     = await _ctx.Gifts.CountAsync(g => g.IsActive && g.Stock < 5, ct);
            var dist    = await _ctx.Gifts.SumAsync(g => (int?)g.TotalDistributed, ct) ?? 0;
            return (total, active, low, dist);
        }

        public async Task<IEnumerable<(int Year, int Month, int Quantity)>> GetMonthlyDistributionAsync(DateTime from, CancellationToken ct = default)
        {
            var rows = await _ctx.GiftDistributions
                .Where(d => d.DistributedAt >= from)
                .GroupBy(d => new { d.DistributedAt.Year, d.DistributedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(x => x.Quantity) })
                .ToListAsync(ct);
            return rows.Select(r => (r.Year, r.Month, r.Total));
        }

        public async Task<IEnumerable<(int Quarter, int Quantity)>> GetQuarterlyDistributionAsync(int year, CancellationToken ct = default)
        {
            var rows = await _ctx.GiftDistributions
                .Where(d => d.DistributedAt.Year == year)
                .GroupBy(d => (d.DistributedAt.Month - 1) / 3 + 1)
                .Select(g => new { Quarter = g.Key, Total = g.Sum(x => x.Quantity) })
                .ToListAsync(ct);
            return rows.Select(r => (r.Quarter, r.Total));
        }

        public async Task<IEnumerable<(int GiftId, string Name, string? ImageUrl, int Distributed)>> GetTopGiftsAsync(int year, int take, CancellationToken ct = default)
        {
            var rows = await _ctx.GiftDistributions
                .Where(d => d.DistributedAt.Year == year)
                .GroupBy(d => new { d.GiftId, d.Gift!.Name, d.Gift.ThumbnailUrl })
                .Select(g => new
                {
                    g.Key.GiftId,
                    g.Key.Name,
                    ImageUrl     = g.Key.ThumbnailUrl,
                    Distributed  = g.Sum(x => x.Quantity),
                })
                .OrderByDescending(x => x.Distributed)
                .Take(take)
                .ToListAsync(ct);
            return rows.Select(r => (r.GiftId, r.Name, r.ImageUrl, r.Distributed));
        }
    }
}
