using E_LaptopShop.Domain.Entities;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IGiftRepository
    {
        Task<IEnumerable<Gift>> GetAllAsync(bool activeOnly = false, CancellationToken ct = default);
        Task<Gift?> GetByIdAsync(int id, CancellationToken ct = default);
        Task<Gift> CreateAsync(Gift gift, CancellationToken ct = default);
        Task<Gift> UpdateAsync(Gift gift, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);

        // ProductGifts — link/unlink gifts to products
        Task<IEnumerable<ProductGift>> GetProductGiftsAsync(int productId, CancellationToken ct = default);
        Task<IEnumerable<ProductGift>> GetByGiftIdAsync(int giftId, CancellationToken ct = default);
        Task AddProductGiftAsync(int productId, int giftId, int quantity, decimal price, string? note, CancellationToken ct = default);
        Task RemoveProductGiftAsync(int id, CancellationToken ct = default);
        Task<bool> ProductHasGiftsAsync(int productId, CancellationToken ct = default);

        // Stats — return value tuples to keep Domain layer clean
        Task<(int Total, int Active, int LowStock, int TotalDistributed)> GetCatalogCountsAsync(CancellationToken ct = default);
        Task<IEnumerable<(int Year, int Month, int Quantity)>> GetMonthlyDistributionAsync(DateTime from, CancellationToken ct = default);
        Task<IEnumerable<(int Quarter, int Quantity)>> GetQuarterlyDistributionAsync(int year, CancellationToken ct = default);
        Task<IEnumerable<(int GiftId, string Name, string? ImageUrl, int Distributed)>> GetTopGiftsAsync(int year, int take, CancellationToken ct = default);
    }
}
