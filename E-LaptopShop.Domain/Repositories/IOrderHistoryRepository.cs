using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IOrderHistoryRepository
    {
        Task<IEnumerable<OrderHistory>> GetByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<OrderHistory> AddAsync(OrderHistory history, CancellationToken ct = default);
    }
}
