using System;
using System.Collections.Generic;

namespace E_LaptopShop.Application.DTOs
{
    /// <summary>Quyền của người đang đăng nhập (FE dùng để ẩn/hiện menu và nút).</summary>
    public class MyPermissionsDto
    {
        public int UserId { get; set; }
        public int RoleId { get; set; }
        public string RoleCode { get; set; } = "";
        public string RoleName { get; set; } = "";
        public bool IsSuperAdmin { get; set; }
        /// <summary>Có ít nhất một quyền quản trị → được vào trang /admin.</summary>
        public bool IsStaff { get; set; }
        public List<string> Permissions { get; set; } = new();
    }

    public class RolePermissionsDto
    {
        public int RoleId { get; set; }
        public string RoleCode { get; set; } = "";
        public string RoleName { get; set; } = "";
        public bool IsActive { get; set; }
        /// <summary>SUPER_ADMIN: luôn toàn quyền, không chỉnh được.</summary>
        public bool IsLocked { get; set; }
        /// <summary>Vai trò của khách (Customer/VIP/Partner): không có quyền quản trị.</summary>
        public bool IsCustomerRole { get; set; }
        public int UserCount { get; set; }
        public List<string> Permissions { get; set; } = new();
        public List<string> DefaultPermissions { get; set; } = new();
    }

    public class UpdateRolePermissionsRequest
    {
        public List<string> Permissions { get; set; } = new();
    }

    public class AuditLogDto
    {
        public long Id { get; set; }
        public int? UserId { get; set; }
        public string? UserName { get; set; }
        public string? UserEmail { get; set; }
        public string EntityName { get; set; } = "";
        public string? EntityId { get; set; }
        public string Action { get; set; } = "";
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
