using System.Text.Json.Serialization;

public class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string Slug { get; set; } = null!;
    public int? ParentId { get; set; }
    /// <summary>Nhóm ngành hàng đang lưu (null = theo danh mục cha, gốc thì là laptop).</summary>
    public int? GroupId { get; set; }
    /// <summary>Mã nhóm (khi GroupId có giá trị).</summary>
    public string? GroupCode { get; set; }
    public bool IsActive { get; set; }
    public int DisplayOrder { get; set; }
}
public class CategoryCreateRequestDto
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    /// <summary>Danh mục cha (null = danh mục gốc).</summary>
    public int? ParentId { get; set; }
    /// <summary>Nhóm ngành hàng. Null: theo danh mục cha, danh mục gốc thì là laptop. Khác nhóm của cha → 422.</summary>
    public int? GroupId { get; set; }
    public int? DisplayOrder { get; set; }
}
public class CategoryUpdateRequestDto
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public string? Slug { get; set; } = null!;
    /// <summary>Null: giữ nguyên; 0: chuyển thành danh mục gốc; &gt; 0: chuyển vào danh mục cha này (cùng nhóm, không tạo vòng).</summary>
    public int? ParentId { get; set; }
    /// <summary>Null: giữ nguyên. Đổi nhóm: danh mục con và bộ thuộc tính riêng của chúng đi theo.</summary>
    public int? GroupId { get; set; }
    /// <summary>Null: giữ nguyên. Tắt danh mục → sản phẩm trong danh mục (và con) không hiện ở cửa hàng.</summary>
    public bool? IsActive { get; set; }
    public int? DisplayOrder { get; set; }
}
