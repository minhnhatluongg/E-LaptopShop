using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IWarrantyCertificateRepository
    {
        Task<WarrantyCertificate?>  GetByCodeAsync         (string warrantyCode,  CancellationToken ct = default);
        Task<WarrantyCertificate?>  GetBySerialNumberAsync (string serialNumber,  CancellationToken ct = default);
        Task<WarrantyCertificate?>  GetByOrderItemIdAsync  (int orderItemId,      CancellationToken ct = default);
        Task<IEnumerable<WarrantyCertificate>> GetByOrderIdAsync (int orderId,    CancellationToken ct = default);
        Task<IEnumerable<WarrantyCertificate>> GetByUserIdAsync  (int userId,     CancellationToken ct = default);
        Task<WarrantyCertificate>   CreateAsync            (WarrantyCertificate w, CancellationToken ct = default);
        Task<bool>                  ExistsForOrderItemAsync(int orderItemId,      CancellationToken ct = default);
    }
}
