using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// Service nghiệp vụ banner — controller → CQRS handler → service này → repository.
    /// </summary>
    public interface IBannerService
    {
        Task<IEnumerable<BannerDto>> GetActiveByPositionAsync(string position, CancellationToken ct = default);
        Task<IEnumerable<BannerDto>> GetAllAsync(CancellationToken ct = default);
        Task<BannerDto?> GetByIdAsync(int id, CancellationToken ct = default);
        Task<BannerDto> CreateAsync(CreateBannerDto dto, CancellationToken ct = default);
        Task<BannerDto?> UpdateAsync(int id, UpdateBannerDto dto, CancellationToken ct = default);
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);
        Task<BannerDto?> SetOrderAsync(int id, int order, CancellationToken ct = default);
    }
}
