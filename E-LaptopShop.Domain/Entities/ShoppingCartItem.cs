using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Domain.Entities
{
    public partial class ShoppingCartItem
    {
        public int Id { get; set; }

        public int ShoppingCartId { get; set; }

        public int ProductId { get; set; }
        /// <summary>Biến thể đã chọn. Null: sản phẩm không có biến thể (giỏ cũ vẫn hợp lệ).</summary>
        public int? VariantId { get; set; }

        public int Quantity { get; set; } = 1;

        public DateTime AddedAt { get; set; } = DateTime.UtcNow;

        public decimal UnitPrice { get; set; }

        public virtual ShoppingCart ShoppingCart { get; set; } = null!;

        public virtual Product Product { get; set; } = null!;
        public virtual ProductVariant? Variant { get; set; }
    }
}
