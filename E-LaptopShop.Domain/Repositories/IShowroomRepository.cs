using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IShowroomRepository
    {
        Task<IEnumerable<Showroom>> GetAllActiveAsync(CancellationToken ct = default);
        Task<IEnumerable<Showroom>> GetAllAsync(CancellationToken ct = default);
        Task<Showroom?>             GetByIdAsync(int id, CancellationToken ct = default);
        Task<Showroom>              CreateAsync(Showroom s, CancellationToken ct = default);
        Task<Showroom>              UpdateAsync(Showroom s, CancellationToken ct = default);
        Task                        DeleteAsync(int id, CancellationToken ct = default);
    }
}
