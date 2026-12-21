using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Domain.Enums
{
    public static class RoleCodes
    {
        public const string SuperAdmin = "SUPER_ADMIN";
        public const string Sales = "SALES";
        public const string Customer = "CUSTOMER";
        public const string Admin = "ADMIN";
        public const string Manager = "MANAGER";
        public const string Warehouse = "WAREHOUSE";
        public const string Support = "SUPPORT";
        public const string Moderator = "MODERATOR";
        public const string Vip = "VIP";
        public const string Partner = "PARTNER";
        public const string It = "IT";                      // Quản trị hệ thống: tài khoản, nhật ký
        public const string StockAuditor = "STOCK_AUDITOR"; // Kiểm kho: đếm hàng, lập phiếu kiểm kho
    }
}
