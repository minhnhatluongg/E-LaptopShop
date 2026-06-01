using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using MediatR;

namespace E_LaptopShop.Application.Features.Orders.Commands.CreateGuestOrder
{
    public class CreateGuestOrderCommandHandler : IRequestHandler<CreateGuestOrderCommand, OrderDto>
    {
        private readonly IOrderRepository _orderRepo;
        private readonly IProductRepository _productRepo;
        private readonly IProductGiftService _giftService;
        private readonly IMapper _mapper;

        public CreateGuestOrderCommandHandler(
            IOrderRepository orderRepo,
            IProductRepository productRepo,
            IProductGiftService giftService,
            IMapper mapper)
        {
            _orderRepo = orderRepo;
            _productRepo = productRepo;
            _giftService = giftService;
            _mapper = mapper;
        }

        public async Task<OrderDto> Handle(CreateGuestOrderCommand request, CancellationToken ct)
        {
            if (request.Items == null || request.Items.Count == 0)
                throw new InvalidOperationException("Giỏ hàng trống");

            // Tính subtotal từ giá hiện tại
            decimal subTotal = 0m;
            var items = new System.Collections.Generic.List<OrderItem>();
            foreach (var it in request.Items)
            {
                var p = await _productRepo.GetByIdAsync(it.ProductId, ct);
                if (p == null) throw new KeyNotFoundException($"Sản phẩm {it.ProductId} không tồn tại");

                var unitPrice = p.Discount.HasValue && p.Discount > 0
                    ? Math.Round(p.Price * (1 - p.Discount.Value / 100m), 0)
                    : p.Price;
                var lineSubTotal = unitPrice * it.Quantity;

                items.Add(new OrderItem
                {
                    ProductId       = p.Id,
                    Quantity        = it.Quantity,
                    UnitPrice       = unitPrice,
                    DiscountPercent = p.Discount ?? 0,
                    SubTotal        = lineSubTotal,
                    Status          = "Pending",
                });
                subTotal += lineSubTotal;

                // Auto-add gifts cho từng main product
                var gifts = await _giftService.GetByProductIdAsync(p.Id, ct);
                foreach (var g in gifts)
                {
                    var giftQty = g.Quantity * it.Quantity;
                    items.Add(new OrderItem
                    {
                        ProductId       = g.GiftProductId,
                        Quantity        = giftQty,
                        UnitPrice       = g.GiftPrice,
                        SubTotal        = g.GiftPrice * giftQty,
                        DiscountPercent = 0,
                        Status          = "Pending",
                        Notes           = $"🎁 Quà tặng kèm SP #{p.Id} ({p.Name})"
                                          + (string.IsNullOrWhiteSpace(g.Note) ? "" : $" · {g.Note}"),
                    });
                    subTotal += g.GiftPrice * giftQty;
                }
            }

            // Lưu thông tin guest vào Notes dưới dạng JSON (để giữ schema, chưa cần migration)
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

            var order = new Order
            {
                OrderNumber    = $"GUEST-{DateTime.UtcNow:yyyyMMddHHmmss}-{new Random().Next(1000, 9999)}",
                UserId         = null,
                OrderDate      = DateTime.UtcNow,
                Status         = "Pending",
                SubTotal       = subTotal,
                DiscountAmount = 0,
                DiscountCode   = request.DiscountCode,
                TaxAmount      = 0,
                ShippingFee    = 0,
                TotalAmount    = subTotal,
                ShippingMethod = request.ShippingMethod,
                PaymentMethod  = request.PaymentMethod,
                IsPaid         = false,
                Notes          = $"GUEST_INFO={guestInfo}" +
                                 (string.IsNullOrWhiteSpace(request.Notes) ? "" : $" | {request.Notes}"),
                CreatedAt      = DateTime.UtcNow,
                CreatedBy      = "guest",
            };

            foreach (var i in items) order.OrderItems.Add(i);

            var created = await _orderRepo.CreateAsync(order, ct);
            var full    = await _orderRepo.GetByIdAsync(created.Id, ct);
            return _mapper.Map<OrderDto>(full);
        }
    }
}
