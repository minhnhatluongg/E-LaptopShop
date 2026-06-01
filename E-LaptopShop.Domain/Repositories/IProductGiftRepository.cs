using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IProductGiftRepository
    {
        Task<IEnumerable<ProductGift>> GetByProductIdAsync(int productId, CancellationToken ct = default);
        Task<ProductGift?> GetByIdAsync(int id, CancellationToken ct = default);
        Task<ProductGift> AddAsync(ProductGift entity, CancellationToken ct = default);
        Task<int> DeleteAsync(int id, CancellationToken ct = default);
        Task<bool> ExistsAsync(int productId, int giftProductId, CancellationToken ct = default);
    }
}
