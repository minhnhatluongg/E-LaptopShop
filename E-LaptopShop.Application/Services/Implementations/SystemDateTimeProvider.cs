using E_LaptopShop.Application.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Implementations
{
    public class SystemDateTimeProvider : IDateTimeProvider
    {
        private static readonly TimeZoneInfo _vnTz =
            TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows()
                    ? "SE Asia Standard Time"  // Windows ID
                    : "Asia/Ho_Chi_Minh");      // Linux/Docker/Azure Linux ID

        public DateTime UtcNow     => DateTime.UtcNow;
        public DateTime Now        => DateTime.Now;
        public DateTime VietnamNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _vnTz);
        public DateOnly Today      => DateOnly.FromDateTime(VietnamNow);
        public DateTimeOffset UtcNowOffset => DateTimeOffset.UtcNow;
    }
}
