using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// Service nghiệp vụ Quà tặng kèm sản phẩm.
    /// Controller chỉ gọi MediatR; handler gọi service này; service gọi repository.
    /// </summary>
    public interface IProductGiftService
    {
        Task<IEnumerable<ProductGiftDto>> GetByProductIdAsync(int productId, CancellationToken ct = default);

        /// <summary>Thêm 1 gift cho product. Trả về DTO đã hydrate.</summary>
        Task<ProductGiftDto> AddAsync(AddProductGiftDto dto, string? createdBy, CancellationToken ct = default);

        Task<int> DeleteAsync(int id, CancellationToken ct = default);
    }
}
