using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface IShowroomService
    {
        Task<IEnumerable<ShowroomDto>> GetAllActiveAsync(CancellationToken ct = default);
        Task<IEnumerable<ShowroomDto>> GetAllAsync(CancellationToken ct = default);
        Task<ShowroomDto?>             GetByIdAsync(int id, CancellationToken ct = default);
        Task<ShowroomDto>              CreateAsync(UpsertShowroomDto dto, CancellationToken ct = default);
        Task<ShowroomDto>              UpdateAsync(int id, UpsertShowroomDto dto, CancellationToken ct = default);
        Task                           DeleteAsync(int id, CancellationToken ct = default);
    }
}
