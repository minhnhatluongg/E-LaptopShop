using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.ShoppingCart.Commands.CreateShoppingCard
{
    /// <summary>
    /// Thêm vào giỏ theo đơn vị bán (sản phẩm hoặc biến thể). Kiểm tra đang bán, đủ tồn; đơn giá = giá bán cuối ở server.
    /// </summary>
    public class AddToCartCommandHandler : IRequestHandler<AddToCartCommand, ShoppingCartItemDto>
    {
        private readonly ICartService _cart;

        public AddToCartCommandHandler(ICartService cart)
        {
            _cart = cart;
        }

        public Task<ShoppingCartItemDto> Handle(AddToCartCommand request, CancellationToken cancellationToken)
            => _cart.AddAsync(request.UserId, request.ProductId, request.VariantId, request.Quantity, cancellationToken);
    }
}
