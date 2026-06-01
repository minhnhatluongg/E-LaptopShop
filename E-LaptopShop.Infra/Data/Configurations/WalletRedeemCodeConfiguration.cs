using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class WalletRedeemCodeConfiguration : IEntityTypeConfiguration<WalletRedeemCode>
    {
        public void Configure(EntityTypeBuilder<WalletRedeemCode> builder)
        {
            builder.ToTable("WalletRedeemCodes");
            builder.HasKey(c => c.Id);

            builder.Property(c => c.Code).IsRequired().HasMaxLength(40);
            builder.HasIndex(c => c.Code).IsUnique().HasDatabaseName("UX_WalletRedeemCodes_Code");

            builder.Property(c => c.Amount).HasColumnType("decimal(18,2)");
            builder.Property(c => c.Note).HasMaxLength(200);
            builder.Property(c => c.CreatedAt).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            builder.Property(c => c.ExpiresAt).HasColumnType("datetime");
            builder.Property(c => c.UsedAt).HasColumnType("datetime");
            builder.Property(c => c.CreatedBy).HasMaxLength(50);

            builder.HasOne(c => c.UsedByUser)
                   .WithMany()
                   .HasForeignKey(c => c.UsedByUserId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
