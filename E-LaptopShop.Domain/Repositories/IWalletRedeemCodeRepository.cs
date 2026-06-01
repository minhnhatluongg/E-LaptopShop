using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IWalletRedeemCodeRepository
    {
        Task<WalletRedeemCode?> GetByCodeAsync(string code, CancellationToken ct = default);
        Task<IEnumerable<WalletRedeemCode>> ListAsync(int pageNumber, int pageSize, CancellationToken ct = default);
        Task<WalletRedeemCode> AddAsync(WalletRedeemCode entity, CancellationToken ct = default);
        Task<WalletRedeemCode> UpdateAsync(WalletRedeemCode entity, CancellationToken ct = default);
        Task<bool> CodeExistsAsync(string code, CancellationToken ct = default);
    }
}
