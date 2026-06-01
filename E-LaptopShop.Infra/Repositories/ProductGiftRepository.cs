using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Repositories
{
    public class ProductGiftRepository : IProductGiftRepository
    {
        private readonly ApplicationDbContext _db;

        public ProductGiftRepository(ApplicationDbContext db) { _db = db; }

        public async Task<IEnumerable<ProductGift>> GetByProductIdAsync(int productId, CancellationToken ct = default)
            => await _db.ProductGifts
                .Include(g => g.GiftProduct)
                    .ThenInclude(p => p!.ProductImages)
                .Where(g => g.ProductId == productId && g.IsActive)
                .AsNoTracking()
                .ToListAsync(ct);

        public async Task<ProductGift?> GetByIdAsync(int id, CancellationToken ct = default)
            => await _db.ProductGifts
                .Include(g => g.GiftProduct)
                    .ThenInclude(p => p!.ProductImages)
                .FirstOrDefaultAsync(g => g.Id == id, ct);

        public async Task<ProductGift> AddAsync(ProductGift entity, CancellationToken ct = default)
        {
            _db.ProductGifts.Add(entity);
            await _db.SaveChangesAsync(ct);
            return entity;
        }

        public async Task<int> DeleteAsync(int id, CancellationToken ct = default)
        {
            var e = await _db.ProductGifts.FirstOrDefaultAsync(g => g.Id == id, ct);
            if (e == null) return 0;
            _db.ProductGifts.Remove(e);
            await _db.SaveChangesAsync(ct);
            return id;
        }

        public async Task<bool> ExistsAsync(int productId, int giftProductId, CancellationToken ct = default)
            => await _db.ProductGifts.AnyAsync(g => g.ProductId == productId && g.GiftProductId == giftProductId, ct);
    }
}
