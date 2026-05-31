using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Repositories
{
    public class WarrantyCertificateRepository : IWarrantyCertificateRepository
    {
        private readonly ApplicationDbContext _db;

        public WarrantyCertificateRepository(ApplicationDbContext db) => _db = db;

        public async Task<WarrantyCertificate?> GetByCodeAsync(string warrantyCode, CancellationToken ct = default) =>
            await _db.WarrantyCertificates
                .Include(w => w.Product)
                .Include(w => w.Order)
                .Include(w => w.OrderItem)
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.WarrantyCode == warrantyCode, ct);

        public async Task<WarrantyCertificate?> GetBySerialNumberAsync(string serialNumber, CancellationToken ct = default) =>
            await _db.WarrantyCertificates
                .Include(w => w.Product)
                .Include(w => w.Order)
                .Include(w => w.OrderItem)
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.SerialNumber == serialNumber, ct);

        public async Task<WarrantyCertificate?> GetByOrderItemIdAsync(int orderItemId, CancellationToken ct = default) =>
            await _db.WarrantyCertificates
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.OrderItemId == orderItemId, ct);

        public async Task<IEnumerable<WarrantyCertificate>> GetByOrderIdAsync(int orderId, CancellationToken ct = default) =>
            await _db.WarrantyCertificates
                .Include(w => w.Product)
                .Include(w => w.OrderItem)
                .AsNoTracking()
                .Where(w => w.OrderId == orderId)
                .ToListAsync(ct);

        public async Task<IEnumerable<WarrantyCertificate>> GetByUserIdAsync(int userId, CancellationToken ct = default) =>
            await _db.WarrantyCertificates
                .Include(w => w.Product)
                .Include(w => w.Order)
                .AsNoTracking()
                .Where(w => w.UserId == userId)
                .OrderByDescending(w => w.CreatedAt)
                .ToListAsync(ct);

        public async Task<bool> ExistsForOrderItemAsync(int orderItemId, CancellationToken ct = default) =>
            await _db.WarrantyCertificates
                .AnyAsync(w => w.OrderItemId == orderItemId, ct);

        public async Task<WarrantyCertificate> CreateAsync(WarrantyCertificate w, CancellationToken ct = default)
        {
            _db.WarrantyCertificates.Add(w);
            await _db.SaveChangesAsync(ct);
            return w;
        }
    }
}
