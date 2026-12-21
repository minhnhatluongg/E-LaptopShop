using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Repositories;
using MediatR;

namespace E_LaptopShop.Application.Features.Orders.Commands.CreateGuestOrder
{
    /// <summary>
    /// Đặt hàng cho khách chưa đăng nhập. Giá, tồn, quà tặng tính ở server và trừ kho trong cùng
    /// transaction (<see cref="IOrderPlacementService"/>). Quy tắc tiền giữ như cũ: chỉ tạm tính,
    /// không VAT/phí ship, mã giảm giá chỉ được lưu lại để nhân viên xử lý.
    /// </summary>
    public class CreateGuestOrderCommandHandler : IRequestHandler<CreateGuestOrderCommand, OrderDto>
    {
        private readonly IOrderRepository _orderRepo;
        private readonly IOrderPlacementService _placement;
        private readonly IMapper _mapper;

        public CreateGuestOrderCommandHandler(IOrderRepository orderRepo, IOrderPlacementService placement, IMapper mapper)
        {
            _orderRepo = orderRepo;
            _placement = placement;
            _mapper = mapper;
        }

        public async Task<OrderDto> Handle(CreateGuestOrderCommand request, CancellationToken ct)
        {
            if (request.Items == null || request.Items.Count == 0)
                throw new InvalidOperationException("Giỏ hàng trống");

            // Thông tin liên hệ lưu trong Notes dạng JSON (giữ định dạng cũ: GUEST_INFO=...)
            var guestInfo = JsonSerializer.Serialize(new
            {
                request.FullName,
                request.Phone,
                request.Email,
                request.Address,
                request.Ward,
                request.District,
                request.City,
            });

            var result = await _placement.PlaceAsync(new OrderPlacementRequest
            {
                UserId         = null,
                FromCart       = false,
                Lines          = request.Items
                    .Select(i => new OrderPlacementLine { ProductId = i.ProductId, VariantId = i.VariantId, Quantity = i.Quantity })
                    .ToList(),
                PaymentMethod  = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "COD" : request.PaymentMethod,
                ShippingMethod = request.ShippingMethod,
                DiscountCode   = request.DiscountCode,
                Notes          = $"GUEST_INFO={guestInfo}" +
                                 (string.IsNullOrWhiteSpace(request.Notes) ? "" : $" | {request.Notes}"),
                IdempotencyKey = request.IdempotencyKey,
            }, ct);

            var full = await _orderRepo.GetByIdAsync(result.OrderId, ct);
            return _mapper.Map<OrderDto>(full);
        }
    }
}
