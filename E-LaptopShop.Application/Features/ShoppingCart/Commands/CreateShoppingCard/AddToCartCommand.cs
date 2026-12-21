using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.ShoppingCart.Commands.CreateShoppingCard
{
    public class AddToCartCommand : IRequest<ShoppingCartItemDto>
    {
        public int UserId { get; set; }
        public int ProductId { get; set; }
        /// <summary>Biến thể đã chọn. Bỏ trống khi sản phẩm không có biến thể hoặc chỉ có một phiên bản bán.</summary>
        public int? VariantId { get; set; }
        public int Quantity { get; set; } = 1;
    }
}
