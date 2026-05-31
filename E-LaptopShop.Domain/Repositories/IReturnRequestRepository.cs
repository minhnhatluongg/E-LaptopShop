using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IReturnRequestRepository
    {
        Task<ReturnRequest?>               GetByIdAsync     (int id,      CancellationToken ct = default);
        Task<IEnumerable<ReturnRequest>>   GetByOrderIdAsync(int orderId, CancellationToken ct = default);
        Task<IEnumerable<ReturnRequest>>   GetByUserIdAsync (int userId,  CancellationToken ct = default);
        Task<IEnumerable<ReturnRequest>>   GetAllAsync      (string? status = null, int page = 1, int pageSize = 20, CancellationToken ct = default);
        Task<ReturnRequest>                CreateAsync      (ReturnRequest r, CancellationToken ct = default);
        Task<ReturnRequest>                UpdateAsync      (ReturnRequest r, CancellationToken ct = default);
    }
}
