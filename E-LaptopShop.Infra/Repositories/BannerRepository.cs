using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using E_LaptopShop.Infra.Repositories.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Repositories
{
    public class BannerRepository : BaseRepository<Banner>, IBannerRepository
    {
        private static readonly TimeZoneInfo _vnTz =
            TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "SE Asia Standard Time" : "Asia/Ho_Chi_Minh");

        public BannerRepository(ApplicationDbContext context, ILogger<BannerRepository> logger)
            : base(context, logger) { }

        public async Task<IEnumerable<Banner>> GetActiveByPositionAsync(
            string position, CancellationToken ct = default)
        {
            // So sánh theo giờ VN vì user nhập StartsAt/EndsAt theo giờ Việt Nam
            var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _vnTz);
            return await GetQueryable()
                .Where(b => b.IsActive
                         && b.Position == position
                         && (b.StartsAt == null || b.StartsAt <= now)
                         && (b.EndsAt   == null || b.EndsAt   >= now))
                .OrderBy(b => b.DisplayOrder)
                .AsNoTracking()
                .ToListAsync(ct);
        }
    }
}
