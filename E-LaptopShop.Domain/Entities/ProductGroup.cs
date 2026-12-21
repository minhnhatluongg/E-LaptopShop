using System;
using System.Collections.Generic;

namespace E_LaptopShop.Domain.Entities
{
    /// <summary>
    /// Nhóm ngành hàng (laptop, pc, ghe-gaming, chuot, ban-phim). Sản phẩm thuộc nhóm qua Category.GroupId.
    /// POCO — xem <c>Infra/Data/Configurations/ProductGroupConfiguration.cs</c>.
    /// </summary>
    public class ProductGroup
    {
        public int Id { get; set; }
        /// <summary>Mã ổn định, chữ thường, không dấu.</summary>
        public string Code { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        /// <summary>Tên icon gợi ý cho giao diện (lucide), ví dụ "laptop", "pc-case".</summary>
        public string? Icon { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public virtual ICollection<Category> Categories { get; set; } = new List<Category>();
        public virtual ICollection<CategoryAttribute> CategoryAttributes { get; set; } = new List<CategoryAttribute>();
    }
}
