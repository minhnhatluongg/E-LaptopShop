using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class StocktakeSessionConfiguration : IEntityTypeConfiguration<StocktakeSession>
    {
        public void Configure(EntityTypeBuilder<StocktakeSession> builder)
        {
            builder.ToTable("StocktakeSessions");
            builder.HasKey(s => s.Id);

            builder.Property(s => s.Code).IsRequired().HasMaxLength(30).IsUnicode(false);
            builder.Property(s => s.Title).IsRequired().HasMaxLength(200);
            builder.Property(s => s.Status).IsRequired().HasMaxLength(20).IsUnicode(false)
                   .HasDefaultValue(StocktakeStatuses.Counting);
            builder.Property(s => s.Scope).HasMaxLength(300);
            builder.Property(s => s.Notes).HasMaxLength(1000);
            builder.Property(s => s.ReviewNote).HasMaxLength(1000);
            builder.Property(s => s.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");

            builder.HasIndex(s => s.Code).IsUnique().HasDatabaseName("UX_StocktakeSessions_Code");
            builder.HasIndex(s => new { s.Status, s.CreatedAt }).HasDatabaseName("IX_StocktakeSessions_Status");

            builder.HasOne(s => s.CreatedBy).WithMany().HasForeignKey(s => s.CreatedByUserId)
                   .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_StocktakeSessions_CreatedBy");
            builder.HasOne(s => s.SubmittedBy).WithMany().HasForeignKey(s => s.SubmittedByUserId)
                   .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_StocktakeSessions_SubmittedBy");
            builder.HasOne(s => s.ReviewedBy).WithMany().HasForeignKey(s => s.ReviewedByUserId)
                   .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_StocktakeSessions_ReviewedBy");

            builder.HasMany(s => s.Items).WithOne(i => i.Session).HasForeignKey(i => i.SessionId)
                   .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_StocktakeItems_Sessions");
        }
    }
}
