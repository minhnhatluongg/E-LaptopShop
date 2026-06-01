using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Domain.Repositories
{
    public interface IWalletRedeemCodeRepository
    {
        Task<WalletRedeemCode?> GetByCodeAsync(string code, CancellationToken ct = default);
        Task<WalletRedeemCode?> GetByIdAsync(int id, CancellationToken ct = default);

        Task<IEnumerable<WalletRedeemCode>> ListAsync(
            int pageNumber, int pageSize,
            string? status = null,          // "active" | "used" | "expired"
            decimal? minAmount = null,
            decimal? maxAmount = null,
            DateTime? from = null,
            DateTime? to = null,
            CancellationToken ct = default);

        Task<WalletRedeemCode> AddAsync(WalletRedeemCode entity, CancellationToken ct = default);
        Task<WalletRedeemCode> UpdateAsync(WalletRedeemCode entity, CancellationToken ct = default);
        Task<bool> CodeExistsAsync(string code, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
        Task<int> BulkDeleteAsync(IEnumerable<int> ids, CancellationToken ct = default);
    }
}
