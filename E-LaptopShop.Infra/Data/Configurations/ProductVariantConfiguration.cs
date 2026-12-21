using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
    {
        public void Configure(EntityTypeBuilder<ProductVariant> builder)
        {
            builder.ToTable("ProductVariants");

            builder.HasKey(pv => pv.Id);

            builder.Property(pv => pv.SKU).IsRequired().HasMaxLength(100);
            builder.Property(pv => pv.Price).HasColumnType("decimal(18,2)");
            builder.Property(pv => pv.CompareAtPrice).HasColumnType("decimal(18,2)");
            builder.Property(pv => pv.CostPrice).HasColumnType("decimal(18,2)");
            builder.Property(pv => pv.Barcode).HasMaxLength(80);
            builder.Property(pv => pv.IsActive).HasDefaultValue(true);
            builder.Property(pv => pv.Name).HasMaxLength(200);
            builder.Property(pv => pv.IsDefault).HasDefaultValue(false);
            builder.Property(pv => pv.DisplayOrder).HasDefaultValue(0);
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ProductVariants_Price", "[Price] >= 0");
                t.HasCheckConstraint("CK_ProductVariants_CompareAtPrice", "[CompareAtPrice] IS NULL OR [CompareAtPrice] >= [Price]");
            });

            // Barcode duy nhất khi có; mỗi sản phẩm tối đa một biến thể mặc định
            builder.HasIndex(pv => pv.Barcode, "UX_ProductVariants_Barcode")
                   .IsUnique()
                   .HasFilter("[Barcode] IS NOT NULL");
            builder.HasIndex(pv => pv.ProductId, "UX_ProductVariants_Product_Default")
                   .IsUnique()
                   .HasFilter("[IsDefault] = 1");

            builder.HasOne(pv => pv.Image)
                   .WithMany()
                   .HasForeignKey(pv => pv.ImageId)
                   .OnDelete(DeleteBehavior.ClientSetNull)
                   .HasConstraintName("FK_ProductVariants_ProductImages");

            builder.Property(pv => pv.CreatedAt)
                   .HasDefaultValueSql("(sysutcdatetime())");

            builder.HasIndex(pv => pv.ProductId)
                   .HasDatabaseName("IX_ProductVariants_ProductId");

            builder.HasIndex(pv => pv.SKU)
                   .IsUnique()
                   .HasDatabaseName("UX_ProductVariants_SKU");

            builder.HasOne(pv => pv.Product)
                   .WithMany(p => p.ProductVariants)
                   .HasForeignKey(pv => pv.ProductId)
                   .HasConstraintName("FK_ProductVariants_Products");

            builder.HasMany(pv => pv.AttributeValue)
                   .WithMany(pav => pav.Variant)
                   .UsingEntity<Dictionary<string, object>>(
                       "ProductVariantValueMap",
                       r => r.HasOne<ProductAttributeValue>().WithMany()
                             .HasForeignKey("AttributeValueId")
                             .OnDelete(DeleteBehavior.ClientSetNull)
                             .HasConstraintName("FK_PVVM_Values"),
                       l => l.HasOne<ProductVariant>().WithMany()
                             .HasForeignKey("VariantId")
                             .HasConstraintName("FK_PVVM_Variants"),
                       j => j.HasKey("VariantId", "AttributeValueId"));
        }
    }
}
