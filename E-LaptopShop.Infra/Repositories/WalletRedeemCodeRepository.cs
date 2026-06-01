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

        public async Task<IEnumerable<WalletRedeemCode>> ListAsync(int pageNumber, int pageSize, CancellationToken ct = default)
            => await _db.WalletRedeemCodes
                .Include(c => c.UsedByUser)
                .OrderByDescending(c => c.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .AsNoTracking()
                .ToListAsync(ct);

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
    }
}
