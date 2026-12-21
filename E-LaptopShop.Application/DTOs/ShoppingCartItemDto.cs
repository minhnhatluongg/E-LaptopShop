using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.DTOs
{
    public class ShoppingCartItemDto
    {
        public int Id { get; set; }
        public int ShoppingCartId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string ProductImageUrl { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public DateTime AddedAt { get; set; }
        public bool IsInStock { get; set; }

        // --- Đơn vị bán (cộng thêm, giỏ cũ có VariantId = null) ---
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public string? Sku { get; set; }
        public string? GroupCode { get; set; }
        /// <summary>Giá niêm yết hiện tại. UnitPrice = giá bán cuối hiện tại (server làm mới khi đọc giỏ).</summary>
        public decimal ListPrice { get; set; }
        /// <summary>Phần trăm giảm để hiển thị (làm tròn).</summary>
        public int DiscountPercent { get; set; }
        /// <summary>Còn bán và đủ hàng cho số lượng trong giỏ.</summary>
        public bool IsAvailable { get; set; } = true;
        public int AvailableQuantity { get; set; }
        /// <summary>Lý do không mua được (ngừng bán, cần chọn phiên bản, không đủ hàng...).</summary>
        public string? UnavailableReason { get; set; }
    }
}
