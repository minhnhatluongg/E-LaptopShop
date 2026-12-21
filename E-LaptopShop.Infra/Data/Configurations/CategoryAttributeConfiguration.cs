using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class CategoryAttributeConfiguration : IEntityTypeConfiguration<CategoryAttribute>
    {
        public void Configure(EntityTypeBuilder<CategoryAttribute> builder)
        {
            builder.ToTable("CategoryAttributes");
            builder.HasKey(x => x.Id).HasName("PK_CategoryAttributes");

            builder.Property(x => x.Section).HasMaxLength(100);
            builder.Property(x => x.DisplayTemplate).HasMaxLength(100);
            builder.Property(x => x.DisplayOrder).HasDefaultValue(0);
            builder.Property(x => x.IsRequired).HasDefaultValue(false);
            builder.Property(x => x.IsFilterable).HasDefaultValue(false);
            builder.Property(x => x.IsComparable).HasDefaultValue(true);
            builder.Property(x => x.ShowOnCard).HasDefaultValue(false);
            builder.Property(x => x.IsVariantOption).HasDefaultValue(false);

            // SQL Server coi NULL bằng nhau trong unique index: mỗi nhóm chỉ một dòng cấp nhóm cho một thuộc tính.
            builder.HasIndex(x => new { x.GroupId, x.CategoryId, x.AttributeId })
                   .IsUnique()
                   .HasFilter(null) // giữ NULL trong index: chặn trùng dòng cấp nhóm
                   .HasDatabaseName("UX_CategoryAttributes_Group_Category_Attribute");
            builder.HasIndex(x => x.AttributeId).HasDatabaseName("IX_CategoryAttributes_AttributeId");
            builder.HasIndex(x => x.CategoryId).HasDatabaseName("IX_CategoryAttributes_CategoryId");

            builder.HasOne(x => x.Group)
                   .WithMany(g => g.CategoryAttributes)
                   .HasForeignKey(x => x.GroupId)
                   .OnDelete(DeleteBehavior.Cascade)
                   .HasConstraintName("FK_CategoryAttributes_ProductGroups");
            builder.HasOne(x => x.Category)
                   .WithMany()
                   .HasForeignKey(x => x.CategoryId)
                   .OnDelete(DeleteBehavior.Cascade)
                   .HasConstraintName("FK_CategoryAttributes_Categories");
            builder.HasOne(x => x.Attribute)
                   .WithMany(a => a.CategoryAttributes)
                   .HasForeignKey(x => x.AttributeId)
                   .OnDelete(DeleteBehavior.Restrict)
                   .HasConstraintName("FK_CategoryAttributes_ProductAttributes");
        }
    }
}
