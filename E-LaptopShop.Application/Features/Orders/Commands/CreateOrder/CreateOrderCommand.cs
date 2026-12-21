using E_LaptopShop.Application.DTOs;
using MediatR;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace E_LaptopShop.Application.Features.Orders.Commands.CreateOrder
{
    public class CreateOrderCommand : IRequest<OrderDto>
    {
        public int UserId { get; set; }

        [Required]
        public int ShippingAddressId { get; set; }

        [Required]
        [StringLength(50)]
        public string PaymentMethod { get; set; } = string.Empty;

        [StringLength(50)]
        public string? ShippingMethod { get; set; }

        [StringLength(100)]
        public string? DiscountCode { get; set; }

        [StringLength(1000)]
        public string? Notes { get; set; }

        // Option: Tạo từ giỏ hàng hoặc từ danh sách items
        public bool CreateFromCart { get; set; } = true;

        // Nếu không tạo từ cart, sử dụng list items này
        public List<CreateOrderItemDto> Items { get; set; } = new List<CreateOrderItemDto>();

        /// <summary>Lấy từ header Idempotency-Key (controller gán), không nhận từ body.</summary>
        [JsonIgnore]
        public string? IdempotencyKey { get; set; }
    }

    public class CreateOrderItemDto
    {
        [Required]
        public int ProductId { get; set; }

        /// <summary>Biến thể đã chọn. Bỏ trống khi sản phẩm không có biến thể hoặc chỉ có một phiên bản bán.</summary>
        public int? VariantId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }

        /// <summary>Không còn được dùng: giá luôn tính ở server. Giữ để không làm hỏng client cũ.</summary>
        public decimal? CustomPrice { get; set; }
    }
}
