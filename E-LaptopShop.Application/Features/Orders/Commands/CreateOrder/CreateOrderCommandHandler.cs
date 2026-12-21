using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.Orders.Commands.CreateOrder
{
    /// <summary>
    /// Đặt hàng của thành viên. Giá, tồn, giảm giá, VAT, phí ship tính ở server trong
    /// <see cref="IOrderPlacementService"/> (một transaction, trừ kho có điều kiện, chống tạo trùng).
    /// CustomPrice từ client bị bỏ qua.
    /// </summary>
    public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, OrderDto>
    {
        private readonly IOrderRepository        _orderRepository;
        private readonly IUserRepository         _userRepository;
        private readonly IUserAddressRepository  _userAddressRepository;
        private readonly IOrderPlacementService  _placement;
        private readonly IMapper                 _mapper;
        private readonly ILogger<CreateOrderCommandHandler> _logger;

        public CreateOrderCommandHandler(
            IOrderRepository orderRepository,
            IUserRepository userRepository,
            IUserAddressRepository userAddressRepository,
            IOrderPlacementService placement,
            IMapper mapper,
            ILogger<CreateOrderCommandHandler> logger)
        {
            _orderRepository       = orderRepository;
            _userRepository        = userRepository;
            _userAddressRepository = userAddressRepository;
            _placement             = placement;
            _mapper                = mapper;
            _logger                = logger;
        }

        public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
        {
            var user = await _userRepository.GetByIdAsync(request.UserId, cancellationToken);
            if (user == null)
                throw new KeyNotFoundException($"User with ID {request.UserId} not found");

            // Địa chỉ giao hàng phải tồn tại & thuộc về user (tránh lỗi FK khi FE gửi id cũ)
            int? shippingAddressId = null;
            if (request.ShippingAddressId is int addrId && addrId > 0)
            {
                var addr = await _userAddressRepository.FindAsync(addrId, request.UserId, cancellationToken);
                if (addr == null)
                    throw new InvalidOperationException(
                        "Địa chỉ giao hàng không hợp lệ hoặc không thuộc về bạn. Vui lòng chọn lại địa chỉ giao hàng.");
                shippingAddressId = addrId;
            }

            if (!request.CreateFromCart && request.Items.Any(i => i.CustomPrice.HasValue))
                _logger.LogWarning("[Order] CustomPrice từ client bị bỏ qua (UserId={UserId}) — giá luôn tính ở server", request.UserId);

            var result = await _placement.PlaceAsync(new OrderPlacementRequest
            {
                UserId            = request.UserId,
                FromCart          = request.CreateFromCart,
                Lines             = request.Items
                    .Select(i => new OrderPlacementLine { ProductId = i.ProductId, VariantId = i.VariantId, Quantity = i.Quantity })
                    .ToList(),
                ShippingAddressId = shippingAddressId,
                PaymentMethod     = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "COD" : request.PaymentMethod,
                ShippingMethod    = request.ShippingMethod,
                DiscountCode      = request.DiscountCode,
                Notes             = request.Notes,
                IdempotencyKey    = request.IdempotencyKey,
            }, cancellationToken);

            if (result.Replayed)
                _logger.LogInformation("[Order] Idempotent replay → order {OrderId} (UserId={UserId})", result.OrderId, request.UserId);

            var created = await _orderRepository.GetByIdAsync(result.OrderId, cancellationToken);
            return _mapper.Map<OrderDto>(created!);
        }
    }
}
