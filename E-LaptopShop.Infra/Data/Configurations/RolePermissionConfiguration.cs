using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
    {
        public void Configure(EntityTypeBuilder<RolePermission> builder)
        {
            builder.ToTable("RolePermissions");

            builder.HasKey(rp => new { rp.RoleId, rp.Permission });

            builder.Property(rp => rp.Permission)
                   .IsRequired()
                   .HasMaxLength(100)
                   .IsUnicode(false);

            builder.Property(rp => rp.GrantedAt)
                   .HasDefaultValueSql("(sysutcdatetime())");

            builder.HasOne(rp => rp.Role)
                   .WithMany(r => r.Permissions)
                   .HasForeignKey(rp => rp.RoleId)
                   .OnDelete(DeleteBehavior.Cascade)
                   .HasConstraintName("FK_RolePermissions_Roles");
        }
    }
}
