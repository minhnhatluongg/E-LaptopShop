namespace E_LaptopShop.Domain.Entities;

public class StocktakeItem
{
    public int Id { get; set; }

    public int SessionId { get; set; }

    public int InventoryId { get; set; }

    public int ProductId { get; set; }

    /// <summary>Tồn trên hệ thống lúc tạo phiếu.</summary>
    public int SystemQuantity { get; set; }

    /// <summary>Số đếm thực tế; null = chưa đếm.</summary>
    public int? CountedQuantity { get; set; }

    /// <summary>Chênh lệch đã áp vào tồn kho khi duyệt (Counted − System).</summary>
    public int? AdjustedQuantity { get; set; }

    public string? Note { get; set; }

    public int? CountedByUserId { get; set; }

    public DateTime? CountedAt { get; set; }

    public virtual StocktakeSession Session { get; set; } = null!;

    public virtual Inventory Inventory { get; set; } = null!;

    public virtual Product Product { get; set; } = null!;
}
