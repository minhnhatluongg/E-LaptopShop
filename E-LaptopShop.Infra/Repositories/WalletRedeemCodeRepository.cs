using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Repositories
{
    public class WalletRedeemCodeRepository : IWalletRedeemCodeRepository
    {
        private readonly ApplicationDbContext _db;

        public WalletRedeemCodeRepository(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<WalletRedeemCode?> GetByCodeAsync(string code, CancellationToken ct = default)
            => await _db.WalletRedeemCodes
                .Include(c => c.UsedByUser)
                .FirstOrDefaultAsync(c => c.Code == code, ct);

        public async Task<WalletRedeemCode?> GetByIdAsync(int id, CancellationToken ct = default)
            => await _db.WalletRedeemCodes.FindAsync(new object[] { id }, ct);

        public async Task<IEnumerable<WalletRedeemCode>> ListAsync(
            int pageNumber, int pageSize,
            string? status = null,
            decimal? minAmount = null,
            decimal? maxAmount = null,
            DateTime? from = null,
            DateTime? to = null,
            CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var q = _db.WalletRedeemCodes.Include(c => c.UsedByUser).AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                q = status.ToLower() switch
                {
                    "used"    => q.Where(c => c.UsedByUserId != null),
                    "active"  => q.Where(c => c.UsedByUserId == null && (c.ExpiresAt == null || c.ExpiresAt > now)),
                    "expired" => q.Where(c => c.UsedByUserId == null && c.ExpiresAt != null && c.ExpiresAt <= now),
                    _         => q,
                };
            }
            if (minAmount.HasValue) q = q.Where(c => c.Amount >= minAmount.Value);
            if (maxAmount.HasValue) q = q.Where(c => c.Amount <= maxAmount.Value);
            if (from.HasValue)      q = q.Where(c => c.CreatedAt >= from.Value);
            if (to.HasValue)        q = q.Where(c => c.CreatedAt <= to.Value.AddDays(1));

            return await q
                .OrderByDescending(c => c.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);
        }

        public async Task<WalletRedeemCode> AddAsync(WalletRedeemCode entity, CancellationToken ct = default)
        {
            await _db.WalletRedeemCodes.AddAsync(entity, ct);
            await _db.SaveChangesAsync(ct);
            return entity;
        }

        public async Task<WalletRedeemCode> UpdateAsync(WalletRedeemCode entity, CancellationToken ct = default)
        {
            _db.WalletRedeemCodes.Update(entity);
            await _db.SaveChangesAsync(ct);
            return entity;
        }

        public async Task<bool> CodeExistsAsync(string code, CancellationToken ct = default)
            => await _db.WalletRedeemCodes.AnyAsync(c => c.Code == code, ct);

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            var entity = await _db.WalletRedeemCodes.FindAsync(new object[] { id }, ct);
            if (entity != null)
            {
                _db.WalletRedeemCodes.Remove(entity);
                await _db.SaveChangesAsync(ct);
            }
        }

        public async Task<int> BulkDeleteAsync(IEnumerable<int> ids, CancellationToken ct = default)
        {
            var idList = ids.ToList();
            var entities = await _db.WalletRedeemCodes
                .Where(c => idList.Contains(c.Id) && c.UsedByUserId == null) // only delete unused
                .ToListAsync(ct);
            if (!entities.Any()) return 0;
            _db.WalletRedeemCodes.RemoveRange(entities);
            await _db.SaveChangesAsync(ct);
            return entities.Count;
        }
    }
}
