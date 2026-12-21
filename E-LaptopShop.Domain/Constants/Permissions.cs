using System;
using System.Collections.Generic;
using System.Linq;
using E_LaptopShop.Domain.Enums;

namespace E_LaptopShop.Domain.Constants
{
    /// <summary>
    /// Mã quyền (permission) dùng cho phân quyền theo vai trò.
    /// Danh mục quyền nằm trong code (nguồn chuẩn), còn vai trò nào có quyền nào thì lưu ở bảng RolePermissions
    /// và chỉnh được trên trang "Phân quyền".
    /// Thêm quyền mới: khai báo hằng ở đây + thêm vào <see cref="PermissionCatalog.Groups"/>.
    /// </summary>
    public static class Permissions
    {
        public const string DashboardView = "dashboard.view";

        public const string ProductsView = "products.view";
        public const string ProductsManage = "products.manage";
        public const string CategoriesManage = "categories.manage";
        public const string BrandsManage = "brands.manage";
        public const string BannersManage = "banners.manage";
        public const string ShowroomsManage = "showrooms.manage";
        public const string ReviewsModerate = "reviews.moderate";
        public const string PostsManage = "posts.manage";
        public const string PostsPublish = "posts.publish";

        public const string InventoryView = "inventory.view";
        public const string InventoryAdjust = "inventory.adjust";
        public const string InventoryStocktake = "inventory.stocktake";
        public const string SuppliersManage = "suppliers.manage";
        public const string PurchasingView = "purchasing.view";
        public const string PurchasingManage = "purchasing.manage";
        public const string PurchasingReceive = "purchasing.receive";

        public const string OrdersView = "orders.view";
        public const string OrdersManage = "orders.manage";
        public const string OrdersFulfill = "orders.fulfill";
        public const string ReturnsManage = "returns.manage";
        public const string CouponsManage = "coupons.manage";
        public const string GiftsManage = "gifts.manage";

        public const string CustomersView = "customers.view";
        public const string LoyaltyManage = "loyalty.manage";
        public const string WalletManage = "wallet.manage";
        public const string NotificationsSend = "notifications.send";

        public const string UsersManage = "users.manage";
        public const string RolesView = "roles.view";
        public const string RolesManage = "roles.manage";
        public const string SystemManage = "system.manage";
        public const string AuditView = "audit.view";
    }

    public sealed record PermissionInfo(string Code, string Name, string Description);

    public sealed record PermissionGroup(string Key, string Name, IReadOnlyList<PermissionInfo> Permissions);

    public static class PermissionCatalog
    {
        public static readonly IReadOnlyList<PermissionGroup> Groups = new List<PermissionGroup>
        {
            new("overview", "Tổng quan", new List<PermissionInfo>
            {
                new(Permissions.DashboardView, "Xem dashboard", "Doanh thu, biểu đồ đơn hàng, sản phẩm bán chạy"),
            }),
            new("catalog", "Sản phẩm & nội dung", new List<PermissionInfo>
            {
                new(Permissions.ProductsView, "Xem sản phẩm", "Danh sách sản phẩm trong trang quản trị, lịch sử giá"),
                new(Permissions.ProductsManage, "Quản lý sản phẩm", "Thêm, sửa, xóa sản phẩm, ảnh, thông số, biến thể, quà kèm"),
                new(Permissions.CategoriesManage, "Quản lý danh mục", "Thêm, sửa, xóa danh mục sản phẩm"),
                new(Permissions.BrandsManage, "Quản lý thương hiệu", "Thêm, sửa, xóa thương hiệu"),
                new(Permissions.BannersManage, "Quản lý banner", "Banner trang chủ, thứ tự hiển thị"),
                new(Permissions.ShowroomsManage, "Quản lý showroom", "Địa chỉ cửa hàng, giờ mở cửa"),
                new(Permissions.ReviewsModerate, "Kiểm duyệt đánh giá", "Ẩn/xóa bình luận và đánh giá sản phẩm của khách"),
                new(Permissions.PostsManage, "Viết bài blog", "Soạn, sửa bài viết, gửi duyệt"),
                new(Permissions.PostsPublish, "Duyệt & đăng bài", "Xuất bản, gỡ bài, xóa bài của người khác"),
            }),
            new("warehouse", "Kho hàng", new List<PermissionInfo>
            {
                new(Permissions.InventoryView, "Xem tồn kho", "Tồn kho, lịch sử xuất nhập, phiếu kiểm kho"),
                new(Permissions.InventoryAdjust, "Điều chỉnh tồn kho", "Sửa số tồn, mức tồn tối thiểu, duyệt phiếu kiểm kho"),
                new(Permissions.InventoryStocktake, "Kiểm kho", "Tạo phiếu kiểm kho, nhập số đếm thực tế, gửi duyệt"),
                new(Permissions.SuppliersManage, "Quản lý nhà cung cấp", "Thêm, sửa, ngừng hợp tác nhà cung cấp"),
                new(Permissions.PurchasingView, "Xem phiếu nhập", "Danh sách và chi tiết phiếu nhập hàng"),
                new(Permissions.PurchasingManage, "Lập phiếu nhập", "Tạo, sửa, hủy phiếu nhập hàng từ nhà cung cấp"),
                new(Permissions.PurchasingReceive, "Nhận hàng", "Xác nhận số lượng thực nhận, cộng vào tồn kho"),
            }),
            new("sales", "Bán hàng", new List<PermissionInfo>
            {
                new(Permissions.OrdersView, "Xem đơn hàng", "Danh sách và chi tiết mọi đơn hàng"),
                new(Permissions.OrdersManage, "Xử lý đơn hàng", "Xác nhận, đổi mọi trạng thái, hủy đơn"),
                new(Permissions.OrdersFulfill, "Đóng gói & giao hàng", "Chỉ chuyển đơn sang Đang xử lý, Đang giao, Đã giao"),
                new(Permissions.ReturnsManage, "Xử lý đổi trả", "Duyệt, từ chối, hoàn tiền yêu cầu đổi trả"),
                new(Permissions.CouponsManage, "Quản lý mã giảm giá", "Tạo, sửa, xóa coupon"),
                new(Permissions.GiftsManage, "Quản lý quà tặng", "Quà tặng, gán quà cho sản phẩm"),
            }),
            new("customers", "Khách hàng & tài chính", new List<PermissionInfo>
            {
                new(Permissions.CustomersView, "Xem khách hàng", "Danh sách tài khoản, địa chỉ, thông tin liên hệ"),
                new(Permissions.LoyaltyManage, "Cấu hình hạng thành viên", "Ngưỡng chi tiêu, ưu đãi theo hạng"),
                new(Permissions.WalletManage, "Quản lý ví", "Nạp, điều chỉnh, khóa ví, tạo mã nạp tiền"),
                new(Permissions.NotificationsSend, "Gửi thông báo", "Gửi thông báo cho một hoặc tất cả khách"),
            }),
            new("system", "Hệ thống", new List<PermissionInfo>
            {
                new(Permissions.UsersManage, "Quản lý tài khoản", "Tạo, sửa, khóa tài khoản, gán vai trò"),
                new(Permissions.RolesView, "Xem phân quyền", "Xem vai trò và ma trận quyền"),
                new(Permissions.RolesManage, "Chỉnh phân quyền", "Bật/tắt quyền của từng vai trò"),
                new(Permissions.SystemManage, "Cấu hình hệ thống", "Kiểm tra email, công cụ kỹ thuật"),
                new(Permissions.AuditView, "Xem nhật ký hệ thống", "Ai đã đổi quyền, tồn kho, tài khoản, lúc nào"),
            }),
        };

        public static readonly IReadOnlyList<string> All =
            Groups.SelectMany(g => g.Permissions).Select(p => p.Code).ToList();

        private static readonly HashSet<string> AllSet = new(All, StringComparer.OrdinalIgnoreCase);

        public static bool IsValid(string code) => AllSet.Contains(code);

        /// <summary>Quyền mà nếu một vai trò có thì vai trò đó được coi là "đặc quyền" (chỉ người có roles.manage mới gán được).</summary>
        public static readonly IReadOnlyList<string> Privileged = new[]
        {
            Permissions.RolesManage, Permissions.UsersManage
        };

        /// <summary>Vai trò dành cho khách hàng: không được gán quyền quản trị.</summary>
        public static readonly IReadOnlyList<string> CustomerRoleCodes = new[]
        {
            RoleCodes.Customer, RoleCodes.Vip, RoleCodes.Partner
        };

        /// <summary>
        /// Quyền mặc định của từng vai trò (dùng khi bảng RolePermissions còn trống và cho nút "Khôi phục mặc định").
        /// SUPER_ADMIN luôn có toàn quyền, không cần liệt kê.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Defaults =
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
            {
                [RoleCodes.Admin] = All,

                [RoleCodes.Manager] = All
                    .Where(p => p is not (Permissions.RolesManage or Permissions.SystemManage))
                    .ToList(),

                [RoleCodes.It] = new[]
                {
                    Permissions.UsersManage, Permissions.CustomersView, Permissions.RolesView,
                    Permissions.SystemManage, Permissions.AuditView,
                },

                [RoleCodes.Sales] = new[]
                {
                    Permissions.DashboardView, Permissions.ProductsView, Permissions.InventoryView,
                    Permissions.OrdersView, Permissions.OrdersManage, Permissions.CustomersView,
                    Permissions.CouponsManage, Permissions.GiftsManage,
                },

                [RoleCodes.Warehouse] = new[]
                {
                    Permissions.ProductsView, Permissions.InventoryView, Permissions.InventoryAdjust,
                    Permissions.InventoryStocktake, Permissions.SuppliersManage, Permissions.PurchasingView,
                    Permissions.PurchasingManage, Permissions.PurchasingReceive,
                    Permissions.OrdersView, Permissions.OrdersFulfill,
                },

                [RoleCodes.StockAuditor] = new[]
                {
                    Permissions.ProductsView, Permissions.InventoryView, Permissions.InventoryStocktake,
                    Permissions.PurchasingView,
                },

                [RoleCodes.Moderator] = new[]
                {
                    Permissions.ProductsView, Permissions.ProductsManage, Permissions.CategoriesManage,
                    Permissions.BrandsManage, Permissions.BannersManage, Permissions.ShowroomsManage,
                    Permissions.ReviewsModerate, Permissions.PostsManage, Permissions.InventoryView,
                },

                [RoleCodes.Support] = new[]
                {
                    Permissions.ProductsView, Permissions.OrdersView, Permissions.ReturnsManage,
                    Permissions.CustomersView, Permissions.NotificationsSend, Permissions.ReviewsModerate,
                },
            };
    }
}
