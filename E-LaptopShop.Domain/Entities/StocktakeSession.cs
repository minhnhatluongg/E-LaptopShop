namespace E_LaptopShop.Domain.Entities;

/// <summary>
/// Phiếu kiểm kho. Luồng: Counting (đang đếm) → Submitted (chờ duyệt) → Approved (đã cân bằng kho) | Cancelled.
/// Người kiểm kho đếm và gửi duyệt; người có quyền inventory.adjust duyệt để áp chênh lệch vào tồn kho.
/// </summary>
public class StocktakeSession
{
    public int Id { get; set; }

    public string Code { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string Status { get; set; } = StocktakeStatuses.Counting;

    /// <summary>Phạm vi lúc tạo phiếu (để hiển thị): ví dụ "Danh mục: Gaming".</summary>
    public string? Scope { get; set; }

    public string? Notes { get; set; }

    public string? ReviewNote { get; set; }

    public int? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int? SubmittedByUserId { get; set; }

    public DateTime? SubmittedAt { get; set; }

    public int? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public virtual User? CreatedBy { get; set; }

    public virtual User? SubmittedBy { get; set; }

    public virtual User? ReviewedBy { get; set; }

    public virtual ICollection<StocktakeItem> Items { get; set; } = new List<StocktakeItem>();
}

public static class StocktakeStatuses
{
    public const string Counting = "Counting";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Cancelled = "Cancelled";
}
