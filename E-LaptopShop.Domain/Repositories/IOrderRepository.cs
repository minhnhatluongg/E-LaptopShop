using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Domain.Repositories.Base;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IOrderRepository : IBaseRepository<Order>
    {
        Task<Order> GetByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken = default);
        Task<IEnumerable<Order>> GetByUserIdAsync(int userId, int page = 1, int pageSize = 10, CancellationToken cancellationToken = default);
        Task<IEnumerable<Order>> GetAllAsync(int page = 1, int pageSize = 10, CancellationToken cancellationToken = default);
        Task<IEnumerable<Order>> GetByStatusAsync(OrderStatus status, int page = 1, int pageSize = 10, CancellationToken cancellationToken = default);

        Task<(IEnumerable<Order> Orders, int TotalCount)> GetPagedAsync(
            int page = 1,
            int pageSize = 15,
            int? userId = null,
            OrderStatus? status = null,
            string? searchTerm = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            CancellationToken cancellationToken = default);

        Task<Order> CreateAsync(Order order, CancellationToken cancellationToken = default);
        Task<Order> UpdateStatusAsync(int orderId, OrderStatus status, string updatedBy,
            string? trackingNumber = null, string? cancelReason = null,
            DateTime? estimatedDelivery = null, CancellationToken cancellationToken = default);
        Task<bool> CanCancelAsync(int orderId, CancellationToken cancellationToken = default);
        Task<int> GetTotalCountAsync(CancellationToken cancellationToken = default);
        Task<int> GetTotalCountByUserAsync(int userId, CancellationToken cancellationToken = default);
    }
}
