using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Repositories
{
    public class ShowroomRepository : IShowroomRepository
    {
        private readonly ApplicationDbContext _db;
        public ShowroomRepository(ApplicationDbContext db) => _db = db;

        public async Task<IEnumerable<Showroom>> GetAllActiveAsync(CancellationToken ct = default) =>
            await _db.Showrooms
                .AsNoTracking()
                .Where(s => s.IsActive)
                .OrderBy(s => s.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync(ct);

        public async Task<IEnumerable<Showroom>> GetAllAsync(CancellationToken ct = default) =>
            await _db.Showrooms
                .AsNoTracking()
                .OrderBy(s => s.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync(ct);

        public async Task<Showroom?> GetByIdAsync(int id, CancellationToken ct = default) =>
            await _db.Showrooms.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);

        public async Task<Showroom> CreateAsync(Showroom s, CancellationToken ct = default)
        {
            _db.Showrooms.Add(s);
            await _db.SaveChangesAsync(ct);
            return s;
        }

        public async Task<Showroom> UpdateAsync(Showroom s, CancellationToken ct = default)
        {
            s.UpdatedAt = DateTime.UtcNow;
            _db.Showrooms.Update(s);
            await _db.SaveChangesAsync(ct);
            return s;
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            var s = await _db.Showrooms.FindAsync(new object[] { id }, ct);
            if (s != null)
            {
                _db.Showrooms.Remove(s);
                await _db.SaveChangesAsync(ct);
            }
        }
    }
}
