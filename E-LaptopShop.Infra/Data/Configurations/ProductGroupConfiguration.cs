using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class ProductGroupConfiguration : IEntityTypeConfiguration<ProductGroup>
    {
        public void Configure(EntityTypeBuilder<ProductGroup> builder)
        {
            builder.ToTable("ProductGroups");
            builder.HasKey(g => g.Id).HasName("PK_ProductGroups");

            builder.Property(g => g.Code).IsRequired().HasMaxLength(50).IsUnicode(false);
            builder.Property(g => g.Name).IsRequired().HasMaxLength(100);
            builder.Property(g => g.Description).HasMaxLength(500);
            builder.Property(g => g.Icon).HasMaxLength(50).IsUnicode(false);
            builder.Property(g => g.DisplayOrder).HasDefaultValue(0);
            builder.Property(g => g.IsActive).HasDefaultValue(true);
            builder.Property(g => g.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(g => g.Code).IsUnique().HasDatabaseName("UX_ProductGroups_Code");

            // Dữ liệu hệ thống: mã nhóm ổn định. Script nâng cấp 21 chèn cùng Id/Code.
            var at = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc);
            builder.HasData(
                new ProductGroup { Id = 1, Code = ProductGroupCodes.Laptop, Name = "Laptop", Icon = "laptop", DisplayOrder = 1, IsActive = true, CreatedAt = at,
                    Description = "Laptop văn phòng, gaming, đồ họa và máy trạm." },
                new ProductGroup { Id = 2, Code = ProductGroupCodes.Pc, Name = "PC Gaming", Icon = "pc-case", DisplayOrder = 2, IsActive = true, CreatedAt = at,
                    Description = "Máy tính để bàn lắp sẵn cho chơi game và làm việc." },
                new ProductGroup { Id = 3, Code = ProductGroupCodes.GamingChair, Name = "Ghế gaming", Icon = "armchair", DisplayOrder = 3, IsActive = true, CreatedAt = at,
                    Description = "Ghế gaming và ghế công thái học." },
                new ProductGroup { Id = 4, Code = ProductGroupCodes.Mouse, Name = "Chuột máy tính", Icon = "mouse", DisplayOrder = 4, IsActive = true, CreatedAt = at,
                    Description = "Chuột gaming, chuột không dây và chuột công thái học." },
                new ProductGroup { Id = 5, Code = ProductGroupCodes.Keyboard, Name = "Bàn phím", Icon = "keyboard", DisplayOrder = 5, IsActive = true, CreatedAt = at,
                    Description = "Bàn phím cơ, bàn phím không dây." });
        }
    }
}
