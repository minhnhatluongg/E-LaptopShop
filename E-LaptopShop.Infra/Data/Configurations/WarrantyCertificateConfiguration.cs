using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class WarrantyCertificateConfiguration : IEntityTypeConfiguration<WarrantyCertificate>
    {
        public void Configure(EntityTypeBuilder<WarrantyCertificate> b)
        {
            b.ToTable("WarrantyCertificates");

            b.HasKey(w => w.Id);

            b.Property(w => w.WarrantyCode)
             .IsRequired()
             .HasMaxLength(50);

            b.HasIndex(w => w.WarrantyCode)
             .IsUnique()
             .HasDatabaseName("UQ_WarrantyCertificates_Code");

            b.HasIndex(w => w.SerialNumber)
             .HasDatabaseName("IX_WarrantyCertificates_Serial");

            b.HasIndex(w => w.OrderItemId)
             .IsUnique()
             .HasDatabaseName("UQ_WarrantyCertificates_OrderItemId");

            b.HasIndex(w => w.OrderId)
             .HasDatabaseName("IX_WarrantyCertificates_OrderId");

            b.Property(w => w.ProductName)
             .IsRequired()
             .HasMaxLength(255);

            b.Property(w => w.SerialNumber).HasMaxLength(100);
            b.Property(w => w.Status).IsRequired().HasMaxLength(50).HasDefaultValue("Active");
            b.Property(w => w.Notes).HasMaxLength(500);

            b.Property(w => w.WarrantyMonths).HasDefaultValue(24);

            b.Property(w => w.PurchaseDate).HasColumnType("datetime");
            b.Property(w => w.StartDate).HasColumnType("datetime");
            b.Property(w => w.EndDate).HasColumnType("datetime");
            b.Property(w => w.CreatedAt)
             .HasColumnType("datetime")
             .HasDefaultValueSql("(getdate())");

            b.HasOne(w => w.Order)
             .WithMany()
             .HasForeignKey(w => w.OrderId)
             .OnDelete(DeleteBehavior.Restrict)
             .HasConstraintName("FK_Warranty_Orders");

            b.HasOne(w => w.OrderItem)
             .WithMany()
             .HasForeignKey(w => w.OrderItemId)
             .OnDelete(DeleteBehavior.Restrict)
             .HasConstraintName("FK_Warranty_OrderItems");

            b.HasOne(w => w.Product)
             .WithMany()
             .HasForeignKey(w => w.ProductId)
             .OnDelete(DeleteBehavior.Restrict)
             .HasConstraintName("FK_Warranty_Products");

            b.HasOne(w => w.User)
             .WithMany()
             .HasForeignKey(w => w.UserId)
             .OnDelete(DeleteBehavior.SetNull)
             .HasConstraintName("FK_Warranty_Users");
        }
    }
}
