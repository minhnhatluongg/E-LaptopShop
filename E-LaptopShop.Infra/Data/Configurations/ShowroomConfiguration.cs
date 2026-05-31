using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class ShowroomConfiguration : IEntityTypeConfiguration<Showroom>
    {
        public void Configure(EntityTypeBuilder<Showroom> b)
        {
            b.ToTable("Showrooms");
            b.HasKey(s => s.Id);
            b.Property(s => s.Name).IsRequired().HasMaxLength(150);
            b.Property(s => s.Address).IsRequired().HasMaxLength(300);
            b.Property(s => s.Phone).HasMaxLength(30);
            b.Property(s => s.Email).HasMaxLength(100);
            b.Property(s => s.OpeningHours).HasMaxLength(200);
            b.Property(s => s.MapEmbedUrl).HasMaxLength(1000);
            b.Property(s => s.IsActive).HasDefaultValue(true);
            b.Property(s => s.DisplayOrder).HasDefaultValue(0);
            b.Property(s => s.Status).IsRequired().HasMaxLength(30).HasDefaultValue("Open");
            b.Property(s => s.CreatedAt).HasColumnType("datetime").HasDefaultValueSql("(getdate())");
            b.Property(s => s.UpdatedAt).HasColumnType("datetime");
        }
    }
}
