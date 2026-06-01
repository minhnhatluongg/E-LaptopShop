using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class ProductGiftConfiguration : IEntityTypeConfiguration<ProductGift>
    {
        public void Configure(EntityTypeBuilder<ProductGift> builder)
        {
            builder.ToTable("ProductGifts");
            builder.HasKey(g => g.Id);

            builder.Property(g => g.Quantity).HasDefaultValue(1);
            builder.Property(g => g.GiftPrice).HasColumnType("decimal(18,2)").HasDefaultValue(0m);
            builder.Property(g => g.Note).HasMaxLength(255);
            builder.Property(g => g.IsActive).HasDefaultValue(true);
            builder.Property(g => g.CreatedAt).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            builder.Property(g => g.CreatedBy).HasMaxLength(50);

            // Legacy unique index on (ProductId, GiftProductId) — now GiftProductId is nullable
            builder.HasIndex(g => new { g.ProductId, g.GiftProductId })
                   .HasDatabaseName("IX_ProductGifts_Product_LegacyGift")
                   .HasFilter("[GiftProductId] IS NOT NULL");

            // New unique index on (ProductId, GiftId) for catalog-based gifts
            builder.HasIndex(g => new { g.ProductId, g.GiftId })
                   .HasDatabaseName("IX_ProductGifts_Product_GiftId")
                   .HasFilter("[GiftId] IS NOT NULL");

            builder.HasOne(g => g.Product)
                   .WithMany(p => p.ProductGifts)
                   .HasForeignKey(g => g.ProductId)
                   .OnDelete(DeleteBehavior.Cascade);

            // GiftProductId FK is now optional (nullable)
            builder.HasOne(g => g.GiftProduct)
                   .WithMany()
                   .HasForeignKey(g => g.GiftProductId)
                   .IsRequired(false)
                   .OnDelete(DeleteBehavior.Restrict);

            // GiftId FK — references new Gifts catalog
            builder.HasOne(g => g.Gift)
                   .WithMany(g => g.ProductGifts)
                   .HasForeignKey(g => g.GiftId)
                   .IsRequired(false)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
