using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;

namespace E_LaptopShop.Application.Features.ShoppingCart.Commands.UpdateCartItem
{
    /// <summary>Đổi số lượng (≤ 0 thì xóa, trả null). Tăng vượt tồn → 409; đơn giá làm mới theo giá hiện tại.</summary>
    public class UpdateCartItemCommandHandler : IRequestHandler<UpdateCartItemCommand, ShoppingCartItemDto>
    {
        private readonly ICartService _cart;

        public UpdateCartItemCommandHandler(ICartService cart)
        {
            _cart = cart;
        }

        public async Task<ShoppingCartItemDto> Handle(UpdateCartItemCommand request, CancellationToken cancellationToken)
            => (await _cart.SetQuantityAsync(request.UserId, request.ItemId, request.Quantity, cancellationToken))!;
    }
}
