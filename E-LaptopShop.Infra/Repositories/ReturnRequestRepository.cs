using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Repositories
{
    public class ReturnRequestRepository : IReturnRequestRepository
    {
        private readonly ApplicationDbContext _db;
        public ReturnRequestRepository(ApplicationDbContext db) => _db = db;

        public async Task<ReturnRequest?> GetByIdAsync(int id, CancellationToken ct = default) =>
            await _db.ReturnRequests
                .Include(r => r.Order)
                .Include(r => r.OrderItem).ThenInclude(i => i!.Product)
                .Include(r => r.User)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id, ct);

        public async Task<IEnumerable<ReturnRequest>> GetByOrderIdAsync(int orderId, CancellationToken ct = default) =>
            await _db.ReturnRequests
                .Include(r => r.OrderItem).ThenInclude(i => i!.Product)
                .AsNoTracking()
                .Where(r => r.OrderId == orderId)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync(ct);

        public async Task<IEnumerable<ReturnRequest>> GetByUserIdAsync(int userId, CancellationToken ct = default) =>
            await _db.ReturnRequests
                .Include(r => r.Order)
                .Include(r => r.OrderItem).ThenInclude(i => i!.Product)
                .AsNoTracking()
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync(ct);

        public async Task<IEnumerable<ReturnRequest>> GetAllAsync(
            string? status = null, int page = 1, int pageSize = 20, CancellationToken ct = default)
        {
            var query = _db.ReturnRequests
                .Include(r => r.Order)
                .Include(r => r.User)
                .Include(r => r.OrderItem).ThenInclude(i => i!.Product)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(r => r.Status == status);

            return await query
                .OrderByDescending(r => r.RequestedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);
        }

        public async Task<ReturnRequest> CreateAsync(ReturnRequest r, CancellationToken ct = default)
        {
            _db.ReturnRequests.Add(r);
            await _db.SaveChangesAsync(ct);
            return r;
        }

        public async Task<ReturnRequest> UpdateAsync(ReturnRequest r, CancellationToken ct = default)
        {
            _db.ReturnRequests.Update(r);
            await _db.SaveChangesAsync(ct);
            return r;
        }
    }
}
