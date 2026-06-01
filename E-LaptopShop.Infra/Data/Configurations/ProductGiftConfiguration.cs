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

            // 1 (productId, giftProductId) chỉ map 1 lần
            builder.HasIndex(g => new { g.ProductId, g.GiftProductId })
                   .IsUnique()
                   .HasDatabaseName("UX_ProductGifts_Product_Gift");

            builder.HasOne(g => g.Product)
                   .WithMany()
                   .HasForeignKey(g => g.ProductId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(g => g.GiftProduct)
                   .WithMany()
                   .HasForeignKey(g => g.GiftProductId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
