using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class ProductSpecValueConfiguration : IEntityTypeConfiguration<ProductSpecValue>
    {
        public void Configure(EntityTypeBuilder<ProductSpecValue> builder)
        {
            builder.ToTable("ProductSpecValues", t =>
                t.HasCheckConstraint("CK_ProductSpecValues_HasValue",
                    "[AttributeValueId] IS NOT NULL OR [TextValue] IS NOT NULL OR [NumberValue] IS NOT NULL OR [BoolValue] IS NOT NULL"));
            builder.HasKey(x => x.Id).HasName("PK_ProductSpecValues");

            builder.Property(x => x.TextValue).HasMaxLength(500);
            builder.Property(x => x.NumberValue).HasColumnType("decimal(18,4)");
            builder.Property(x => x.DisplayOrder).HasDefaultValue(0);

            // Một giá trị cho mỗi thuộc tính; MultiOption: một dòng cho mỗi giá trị trong danh sách.
            builder.HasIndex(x => new { x.ProductId, x.AttributeId }, "UX_ProductSpecValues_Product_Attribute_Single")
                   .IsUnique()
                   .HasFilter("[AttributeValueId] IS NULL");
            builder.HasIndex(x => new { x.ProductId, x.AttributeId, x.AttributeValueId }, "UX_ProductSpecValues_Product_Attribute_Value")
                   .IsUnique()
                   .HasFilter("[AttributeValueId] IS NOT NULL");
            // Phục vụ lọc theo thuộc tính
            builder.HasIndex(x => new { x.AttributeId, x.AttributeValueId })
                   .HasDatabaseName("IX_ProductSpecValues_Attribute_Value");
            builder.HasIndex(x => new { x.AttributeId, x.NumberValue })
                   .HasDatabaseName("IX_ProductSpecValues_Attribute_Number");

            builder.HasOne(x => x.Product)
                   .WithMany(p => p.ProductSpecValues)
                   .HasForeignKey(x => x.ProductId)
                   .OnDelete(DeleteBehavior.Cascade)
                   .HasConstraintName("FK_ProductSpecValues_Products");
            builder.HasOne(x => x.Attribute)
                   .WithMany()
                   .HasForeignKey(x => x.AttributeId)
                   .OnDelete(DeleteBehavior.Restrict)
                   .HasConstraintName("FK_ProductSpecValues_ProductAttributes");
            builder.HasOne(x => x.AttributeValue)
                   .WithMany()
                   .HasForeignKey(x => x.AttributeValueId)
                   .OnDelete(DeleteBehavior.Restrict)
                   .HasConstraintName("FK_ProductSpecValues_ProductAttributeValues");
        }
    }
}
