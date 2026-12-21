using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services
{
    public class PermissionService : IPermissionService
    {
        private static readonly TimeSpan UserTtl = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan RoleTtl = TimeSpan.FromMinutes(10);
        private static readonly IReadOnlySet<string> Empty = new HashSet<string>();
        private static readonly IReadOnlySet<string> AllPermissions =
            new HashSet<string>(PermissionCatalog.All, StringComparer.OrdinalIgnoreCase);

        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;
        private readonly IAuditLogger _audit;
        private readonly ILogger<PermissionService> _logger;

        public PermissionService(ApplicationDbContext db, IMemoryCache cache, IAuditLogger audit, ILogger<PermissionService> logger)
        {
            _db = db;
            _cache = cache;
            _audit = audit;
            _logger = logger;
        }

        private sealed record UserAccess(int UserId, int RoleId, string RoleCode, string RoleName, bool IsActive);

        private static string UserKey(int userId) => $"perm:user:{userId}";
        private static string RoleKey(int roleId) => $"perm:role:{roleId}";

        private async Task<UserAccess?> GetUserAccessAsync(int userId, CancellationToken ct)
        {
            if (_cache.TryGetValue(UserKey(userId), out UserAccess? cached))
                return cached;

            var access = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new UserAccess(u.Id, u.RoleId, u.Role.Code, u.Role.Name, u.IsActive && u.Role.IsActive))
                .FirstOrDefaultAsync(ct);

            if (access != null)
                _cache.Set(UserKey(userId), access, UserTtl);
            return access;
        }

        private async Task<IReadOnlySet<string>> GetRolePermissionsAsync(int roleId, string roleCode, CancellationToken ct)
        {
            if (IsSuperAdmin(roleCode))
                return AllPermissions;

            if (_cache.TryGetValue(RoleKey(roleId), out IReadOnlySet<string>? cached) && cached != null)
                return cached;

            var list = await _db.RolePermissions.AsNoTracking()
                .Where(rp => rp.RoleId == roleId)
                .Select(rp => rp.Permission)
                .ToListAsync(ct);

            // Chỉ giữ mã còn trong danh mục (mã cũ đã bị bỏ khỏi code sẽ không còn hiệu lực)
            IReadOnlySet<string> set = new HashSet<string>(list.Where(PermissionCatalog.IsValid), StringComparer.OrdinalIgnoreCase);
            _cache.Set(RoleKey(roleId), set, RoleTtl);
            return set;
        }

        private static bool IsSuperAdmin(string? roleCode) =>
            string.Equals(roleCode, RoleCodes.SuperAdmin, StringComparison.OrdinalIgnoreCase);

        private static bool IsCustomerRole(string? roleCode) =>
            PermissionCatalog.CustomerRoleCodes.Contains(roleCode ?? "", StringComparer.OrdinalIgnoreCase);

        public async Task<IReadOnlySet<string>> GetUserPermissionsAsync(int userId, CancellationToken ct = default)
        {
            var access = await GetUserAccessAsync(userId, ct);
            if (access == null || !access.IsActive)
                return Empty;
            return await GetRolePermissionsAsync(access.RoleId, access.RoleCode, ct);
        }

        public async Task<bool> HasAnyPermissionAsync(int userId, IEnumerable<string> permissions, CancellationToken ct = default)
        {
            var mine = await GetUserPermissionsAsync(userId, ct);
            return permissions.Any(mine.Contains);
        }

        public async Task<MyPermissionsDto> GetMyPermissionsAsync(int userId, CancellationToken ct = default)
        {
            var access = await GetUserAccessAsync(userId, ct)
                         ?? throw new NotFoundException("Không tìm thấy tài khoản.");
            var perms = await GetUserPermissionsAsync(userId, ct);
            return new MyPermissionsDto
            {
                UserId = userId,
                RoleId = access.RoleId,
                RoleCode = access.RoleCode,
                RoleName = access.RoleName,
                IsSuperAdmin = IsSuperAdmin(access.RoleCode),
                IsStaff = perms.Count > 0,
                Permissions = PermissionCatalog.All.Where(perms.Contains).ToList()
            };
        }

        public IReadOnlyList<PermissionGroup> GetCatalog() => PermissionCatalog.Groups;

        public async Task<List<RolePermissionsDto>> GetMatrixAsync(CancellationToken ct = default)
        {
            var roles = await _db.Roles.AsNoTracking()
                .OrderBy(r => r.Id)
                .Select(r => new
                {
                    r.Id, r.Code, r.Name, r.IsActive,
                    UserCount = r.Users.Count(),
                    Perms = r.Permissions.Select(p => p.Permission).ToList()
                })
                .ToListAsync(ct);

            return roles.Select(r =>
            {
                var perms = IsSuperAdmin(r.Code)
                    ? PermissionCatalog.All.ToList()
                    : PermissionCatalog.All.Where(p => r.Perms.Contains(p, StringComparer.OrdinalIgnoreCase)).ToList();
                return new RolePermissionsDto
                {
                    RoleId = r.Id,
                    RoleCode = r.Code,
                    RoleName = r.Name,
                    IsActive = r.IsActive,
                    IsLocked = IsSuperAdmin(r.Code),
                    IsCustomerRole = IsCustomerRole(r.Code),
                    UserCount = r.UserCount,
                    Permissions = perms,
                    DefaultPermissions = DefaultsFor(r.Code)
                };
            })
            // Vai trò nhân viên trước, vai trò khách sau
            .OrderBy(r => r.IsCustomerRole).ThenBy(r => r.IsLocked ? 0 : 1).ThenBy(r => r.RoleId)
            .ToList();
        }

        private static List<string> DefaultsFor(string roleCode)
        {
            if (IsSuperAdmin(roleCode)) return PermissionCatalog.All.ToList();
            return PermissionCatalog.Defaults.TryGetValue(roleCode, out var d) ? d.ToList() : new List<string>();
        }

        public async Task<RolePermissionsDto> UpdateRolePermissionsAsync(
            int actorUserId, int roleId, IEnumerable<string> permissions, CancellationToken ct = default)
        {
            var requested = new HashSet<string>(
                (permissions ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim().ToLowerInvariant()));

            var invalid = requested.Where(p => !PermissionCatalog.IsValid(p)).ToList();
            if (invalid.Count > 0)
                throw new ValidationException($"Quyền không hợp lệ: {string.Join(", ", invalid)}");

            var role = await _db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == roleId, ct)
                       ?? throw new NotFoundException("Không tìm thấy vai trò.");

            if (IsSuperAdmin(role.Code))
                throw new ForbiddenException("Super Admin luôn có toàn quyền, không thể chỉnh.");
            if (IsCustomerRole(role.Code) && requested.Count > 0)
                throw new ForbiddenException("Vai trò khách hàng không được cấp quyền quản trị.");

            var actor = await GetUserAccessAsync(actorUserId, ct) ?? throw new ForbiddenException("Không xác định được người thao tác.");
            var actorIsSuper = IsSuperAdmin(actor.RoleCode);
            if (!actorIsSuper && actor.RoleId == role.Id)
                throw new ForbiddenException("Không thể tự chỉnh quyền của vai trò mình đang giữ. Nhờ Super Admin hoặc người có vai trò khác.");

            var current = new HashSet<string>(role.Permissions.Select(p => p.Permission), StringComparer.OrdinalIgnoreCase);
            var toAdd = requested.Where(p => !current.Contains(p)).ToList();
            var toRemove = role.Permissions.Where(p => !requested.Contains(p.Permission.ToLowerInvariant())).ToList();

            if (!actorIsSuper)
            {
                var actorPerms = await GetUserPermissionsAsync(actorUserId, ct);
                var beyond = toAdd.Concat(toRemove.Select(r => r.Permission))
                                  .Where(p => PermissionCatalog.IsValid(p) && !actorPerms.Contains(p))
                                  .Distinct().ToList();
                if (beyond.Count > 0)
                    throw new ForbiddenException($"Bạn chỉ được bật/tắt những quyền mà bạn đang có. Không có: {string.Join(", ", beyond)}");
            }

            if (toAdd.Count == 0 && toRemove.Count == 0)
                return (await GetMatrixAsync(ct)).First(r => r.RoleId == roleId);

            _db.RolePermissions.RemoveRange(toRemove);
            foreach (var p in toAdd)
                _db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Permission = p, GrantedAt = DateTime.UtcNow, GrantedByUserId = actorUserId });

            _audit.Add("RolePermissions", role.Id.ToString(), "UPDATE",
                oldValues: new { role = role.Code, permissions = current.OrderBy(x => x) },
                newValues: new { role = role.Code, added = toAdd, removed = toRemove.Select(r => r.Permission) },
                userId: actorUserId);

            await _db.SaveChangesAsync(ct);
            _cache.Remove(RoleKey(role.Id));

            _logger.LogInformation("User {Actor} updated permissions of role {Role}: +[{Added}] -[{Removed}]",
                actorUserId, role.Code, string.Join(",", toAdd), string.Join(",", toRemove.Select(r => r.Permission)));

            return (await GetMatrixAsync(ct)).First(r => r.RoleId == roleId);
        }

        private async Task<(string Code, bool Privileged)> DescribeRoleAsync(int roleId, CancellationToken ct)
        {
            var role = await _db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, ct)
                       ?? throw new NotFoundException("Không tìm thấy vai trò.");
            if (IsSuperAdmin(role.Code)) return (role.Code, true);
            var perms = await GetRolePermissionsAsync(role.Id, role.Code, ct);
            return (role.Code, PermissionCatalog.Privileged.Any(perms.Contains));
        }

        public async Task EnsureCanManageUserAsync(int actorUserId, int? targetUserId, int? newRoleId, bool changesAccess, CancellationToken ct = default)
        {
            var actor = await GetUserAccessAsync(actorUserId, ct);
            if (actor == null || !actor.IsActive)
                throw new ForbiddenException("Tài khoản của bạn không còn hiệu lực.");

            var actorIsSuper = IsSuperAdmin(actor.RoleCode);
            var actorPerms = await GetUserPermissionsAsync(actorUserId, ct);
            var actorCanManageRoles = actorPerms.Contains(Permissions.RolesManage);

            if (targetUserId.HasValue)
            {
                var isSelf = targetUserId.Value == actorUserId;
                if (isSelf && (changesAccess || (newRoleId.HasValue && newRoleId.Value != actor.RoleId)))
                    throw new ForbiddenException("Không thể tự đổi vai trò, khóa hoặc xóa tài khoản của chính mình.");

                var target = await _db.Users.AsNoTracking()
                    .Where(u => u.Id == targetUserId.Value)
                    .Select(u => new { u.RoleId })
                    .FirstOrDefaultAsync(ct)
                    ?? throw new NotFoundException("Không tìm thấy tài khoản.");

                if (!isSelf)
                {
                    var (code, privileged) = await DescribeRoleAsync(target.RoleId, ct);
                    if (IsSuperAdmin(code) && !actorIsSuper)
                        throw new ForbiddenException("Chỉ Super Admin được sửa tài khoản Super Admin.");
                    if (privileged && !actorCanManageRoles)
                        throw new ForbiddenException("Tài khoản này có quyền quản trị; chỉ người có quyền \"Chỉnh phân quyền\" mới sửa được.");
                }
            }

            if (newRoleId.HasValue)
            {
                var (code, privileged) = await DescribeRoleAsync(newRoleId.Value, ct);
                if (IsSuperAdmin(code) && !actorIsSuper)
                    throw new ForbiddenException("Chỉ Super Admin được gán vai trò Super Admin.");
                if (privileged && !actorCanManageRoles)
                    throw new ForbiddenException($"Vai trò {code} có quyền quản trị tài khoản/phân quyền; bạn cần quyền \"Chỉnh phân quyền\" để gán.");
            }
        }

        public void InvalidateUser(int userId) => _cache.Remove(UserKey(userId));

        public async Task EnsureDefaultsAsync(CancellationToken ct = default)
        {
            if (await _db.RolePermissions.AnyAsync(ct))
                return;

            var roles = await _db.Roles.AsNoTracking().ToListAsync(ct);
            var rows = new List<RolePermission>();
            foreach (var role in roles)
            {
                if (IsSuperAdmin(role.Code)) continue;
                if (!PermissionCatalog.Defaults.TryGetValue(role.Code, out var perms)) continue;
                rows.AddRange(perms.Select(p => new RolePermission { RoleId = role.Id, Permission = p, GrantedAt = DateTime.UtcNow }));
            }

            if (rows.Count == 0) return;
            _db.RolePermissions.AddRange(rows);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Seeded {Count} default role permissions for {Roles} roles.", rows.Count, rows.Select(r => r.RoleId).Distinct().Count());
        }
    }
}
