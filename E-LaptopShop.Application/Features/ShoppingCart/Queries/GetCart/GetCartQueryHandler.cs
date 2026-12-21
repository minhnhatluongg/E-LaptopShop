using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Repositories;
using MediatR;

namespace E_LaptopShop.Application.Features.ShoppingCart.Queries.GetCart
{
    public class GetCartQueryHandler : IRequestHandler<GetCartQuery, ShoppingCartDto>
    {
        private readonly IShoppingCartRepository _cartRepository;
        private readonly ICartService _cart;
        private readonly IMapper _mapper;

        public GetCartQueryHandler(IShoppingCartRepository cartRepository, ICartService cart, IMapper mapper)
        {
            _cartRepository = cartRepository;
            _cart = cart;
            _mapper = mapper;
        }

        public async Task<ShoppingCartDto> Handle(GetCartQuery request, CancellationToken cancellationToken)
        {
            var cart = await _cartRepository.GetCartWithItemsAsync(request.UserId, cancellationToken);
            var dto = _mapper.Map<ShoppingCartDto>(cart);
            // Giá, biến thể, khả dụng hiện tại tính ở server (giỏ chỉ lưu tạm đơn giá)
            await _cart.EnrichAsync(dto, cancellationToken);
            return dto;
        }
    }
}
