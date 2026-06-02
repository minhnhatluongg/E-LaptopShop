using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Interfaces
{
    public interface IDateTimeProvider
    {
        DateTime UtcNow       { get; }
        DateTime Now          { get; }
        /// <summary>Giờ Việt Nam (UTC+7) — dùng khi so sánh với dữ liệu user nhập theo giờ VN.</summary>
        DateTime VietnamNow   { get; }
        DateOnly Today        { get; }
        DateTimeOffset UtcNowOffset { get; }
    }
}
