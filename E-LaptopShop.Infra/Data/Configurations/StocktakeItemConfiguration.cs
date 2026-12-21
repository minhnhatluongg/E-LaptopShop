using E_LaptopShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace E_LaptopShop.Infra.Data.Configurations
{
    public sealed class StocktakeItemConfiguration : IEntityTypeConfiguration<StocktakeItem>
    {
        public void Configure(EntityTypeBuilder<StocktakeItem> builder)
        {
            builder.ToTable("StocktakeItems");
            builder.HasKey(i => i.Id);

            builder.Property(i => i.Note).HasMaxLength(500);

            builder.HasIndex(i => new { i.SessionId, i.InventoryId }).IsUnique()
                   .HasDatabaseName("UX_StocktakeItems_Session_Inventory");

            // NoAction: tránh nhiều đường cascade (Products → Inventories → StocktakeItems)
            builder.HasOne(i => i.Inventory).WithMany().HasForeignKey(i => i.InventoryId)
                   .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_StocktakeItems_Inventories");
            builder.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId)
                   .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_StocktakeItems_Products");
        }
    }
}
