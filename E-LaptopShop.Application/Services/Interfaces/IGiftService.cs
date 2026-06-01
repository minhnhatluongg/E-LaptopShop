using E_LaptopShop.Application.DTOs;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface IGiftService
    {
        // ── Catalog ───────────────────────────────────────────────────────────
        Task<IEnumerable<GiftDto>> GetAllAsync(bool activeOnly, CancellationToken ct = default);
        Task<GiftDto?> GetByIdAsync(int id, CancellationToken ct = default);
        Task<GiftDto> CreateAsync(UpsertGiftDto dto, string createdBy, CancellationToken ct = default);
        Task<GiftDto> UpdateAsync(int id, UpsertGiftDto dto, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);

        // ── ProductGifts ──────────────────────────────────────────────────────
        Task<IEnumerable<ProductGiftItemDto>> GetProductGiftsAsync(int productId, CancellationToken ct = default);
        Task AddProductGiftAsync(int productId, int giftId, int quantity, decimal price, string? note, CancellationToken ct = default);
        Task RemoveProductGiftAsync(int id, CancellationToken ct = default);

        // ── Stats ─────────────────────────────────────────────────────────────
        Task<GiftStatsDto> GetStatsAsync(int year, CancellationToken ct = default);
    }
}
