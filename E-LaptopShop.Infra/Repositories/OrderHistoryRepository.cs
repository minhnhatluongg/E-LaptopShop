using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Repositories
{
    public class OrderHistoryRepository : IOrderHistoryRepository
    {
        private readonly ApplicationDbContext _db;
        public OrderHistoryRepository(ApplicationDbContext db) => _db = db;

        public async Task<IEnumerable<OrderHistory>> GetByOrderIdAsync(int orderId, CancellationToken ct = default) =>
            await _db.OrderHistories
                .AsNoTracking()
                .Where(h => h.OrderId == orderId)
                .OrderBy(h => h.ChangedAt)
                .ToListAsync(ct);

        public async Task<OrderHistory> AddAsync(OrderHistory history, CancellationToken ct = default)
        {
            _db.OrderHistories.Add(history);
            await _db.SaveChangesAsync(ct);
            return history;
        }
    }
}
