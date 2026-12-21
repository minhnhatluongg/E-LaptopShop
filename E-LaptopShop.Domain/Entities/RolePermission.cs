namespace E_LaptopShop.Domain.Entities;

/// <summary>Một quyền được cấp cho một vai trò. Mã quyền xem E_LaptopShop.Domain.Constants.Permissions.</summary>
public class RolePermission
{
    public int RoleId { get; set; }

    public string Permission { get; set; } = null!;

    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    public int? GrantedByUserId { get; set; }

    public virtual Role Role { get; set; } = null!;
}
