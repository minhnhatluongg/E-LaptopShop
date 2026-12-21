using AutoMapper;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Features.Orders.Commands.UpdateOrderStatus
{
    public class UpdateOrderStatusCommandHandler : IRequestHandler<UpdateOrderStatusCommand, OrderDto>
    {
        private readonly IOrderRepository        _orderRepository;
        private readonly IOrderItemRepository    _orderItemRepository;
        private readonly IOrderHistoryRepository _historyRepository;
        private readonly IOrderPlacementService  _placement;
        private readonly IWalletService          _walletService;
        private readonly ILoyaltyService         _loyaltyService;
        private readonly IWarrantyService        _warrantyService;
        private readonly INotificationService    _notificationService;
        private readonly IMapper                 _mapper;
        private readonly ILogger<UpdateOrderStatusCommandHandler> _logger;

        public UpdateOrderStatusCommandHandler(
            IOrderRepository orderRepository,
            IOrderItemRepository orderItemRepository,
            IOrderHistoryRepository historyRepository,
            IOrderPlacementService placement,
            IWalletService walletService,
            ILoyaltyService loyaltyService,
            IWarrantyService warrantyService,
            INotificationService notificationService,
            IMapper mapper,
            ILogger<UpdateOrderStatusCommandHandler> logger)
        {
            _orderRepository     = orderRepository;
            _orderItemRepository = orderItemRepository;
            _historyRepository   = historyRepository;
            _placement           = placement;
            _walletService       = walletService;
            _loyaltyService      = loyaltyService;
            _warrantyService     = warrantyService;
            _notificationService = notificationService;
            _mapper              = mapper;
            _logger              = logger;
        }

        public async Task<OrderDto> Handle(UpdateOrderStatusCommand request, CancellationToken cancellationToken)
        {
            // Lấy order hiện tại
            var order = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
            if (order == null)
            {
                throw new KeyNotFoundException($"Order with ID {request.OrderId} not found");
            }

            var currentStatus = Enum.Parse<OrderStatus>(order.Status);

            // Validate status transition
            ValidateStatusTransition(currentStatus, request.Status);

            // Giành quyền chuyển trạng thái nguyên tử (UPDATE ... WHERE Status = trạng thái vừa đọc).
            // Hai admin cùng thao tác: chỉ một người thắng, người kia nhận 409 → không hoàn kho/hoàn tiền hai lần.
            var claimed = request.Status == OrderStatus.Cancelled
                ? await _placement.CancelAndReleaseAsync(
                    request.OrderId, new[] { currentStatus.ToString() }, request.UpdatedBy,
                    appendNote: null,
                    releaseNote: $"Hoàn kho — Admin hủy đơn #{order.OrderNumber}",
                    cancelReason: request.CancelReason,
                    ct: cancellationToken)
                : await _placement.TryTransitionStatusAsync(
                    request.OrderId, new[] { currentStatus.ToString() }, request.Status.ToString(),
                    request.UpdatedBy, cancellationToken);
            if (!claimed)
                throw new ConflictException(
                    "Đơn hàng vừa được cập nhật bởi người khác. Vui lòng tải lại trước khi đổi trạng thái.",
                    new { request.OrderId, ExpectedStatus = currentStatus.ToString() }, "ORDER_STATUS_CHANGED");

            // Cập nhật order status + logistics fields
            order = await _orderRepository.UpdateStatusAsync(
                request.OrderId, request.Status, request.UpdatedBy,
                trackingNumber:    request.TrackingNumber,
                cancelReason:      request.CancelReason,
                estimatedDelivery: request.EstimatedDelivery,
                cancellationToken: cancellationToken);

            // Ghi OrderHistory — audit trail mỗi lần đổi status
            await _historyRepository.AddAsync(new Domain.Entities.OrderHistory
            {
                OrderId   = request.OrderId,
                OldStatus = currentStatus.ToString(),
                NewStatus = request.Status.ToString(),
                ChangedAt = DateTime.UtcNow,
                ChangedBy = request.UpdatedBy,
                Notes     = request.Notes,
            }, cancellationToken);

            // Cập nhật additional fields dựa trên status
            await UpdateAdditionalFields(order, request, cancellationToken);

            // Cập nhật status của order items
            await UpdateOrderItemsStatus(request.OrderId, request.Status, cancellationToken);

            // Xử lý logic nghiệp vụ theo status
            await HandleStatusSpecificLogic(order, request, cancellationToken);

            // Load lại order với đầy đủ thông tin
            var updatedOrder = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
            return _mapper.Map<OrderDto>(updatedOrder);
        }

        private void ValidateStatusTransition(OrderStatus currentStatus, OrderStatus newStatus)
        {
            // Define valid status transitions
            // Cho phép admin "đẩy nhanh" đơn tới các trạng thái sau (forward jump),
            // ví dụ Confirmed → Completed, mà vẫn giữ các nhánh huỷ / trả / hoàn tiền.
            var validTransitions = new Dictionary<OrderStatus, List<OrderStatus>>
            {
                [OrderStatus.Pending] = new() { OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Completed, OrderStatus.Cancelled },
                [OrderStatus.Confirmed] = new() { OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Completed, OrderStatus.Cancelled },
                [OrderStatus.Processing] = new() { OrderStatus.Shipped, OrderStatus.Delivered, OrderStatus.Completed, OrderStatus.Cancelled },
                [OrderStatus.Shipped] = new() { OrderStatus.Delivered, OrderStatus.Completed, OrderStatus.Returned },
                [OrderStatus.Delivered] = new() { OrderStatus.Completed, OrderStatus.Returned },
                [OrderStatus.Completed] = new() { OrderStatus.Returned },
                [OrderStatus.Cancelled] = new() { }, // No transitions from cancelled
                [OrderStatus.Returned] = new() { OrderStatus.Refunded },
                [OrderStatus.Refunded] = new() { } // Final state
            };

            if (!validTransitions.ContainsKey(currentStatus) || 
                !validTransitions[currentStatus].Contains(newStatus))
            {
                throw new InvalidOperationException(
                    $"Invalid status transition from {currentStatus} to {newStatus}");
            }
        }

        private async Task UpdateAdditionalFields(Domain.Entities.Order order, UpdateOrderStatusCommand request, CancellationToken cancellationToken)
        {
            var dirty = false;

            switch (request.Status)
            {
                case OrderStatus.Shipped:
                    if (!string.IsNullOrWhiteSpace(request.TrackingNumber))
                    {
                        order.TrackingNumber = request.TrackingNumber;
                        dirty = true;
                    }
                    if (request.EstimatedDelivery.HasValue)
                    {
                        order.EstimatedDelivery = request.EstimatedDelivery;
                        dirty = true;
                    }
                    break;

                case OrderStatus.Delivered:
                    order.UpdatedAt = DateTime.UtcNow;
                    dirty = true;
                    break;

                case OrderStatus.Cancelled:
                    if (!string.IsNullOrWhiteSpace(request.CancelReason))
                    {
                        order.CancelReason = request.CancelReason;
                        dirty = true;
                    }
                    break;
            }

            if (!string.IsNullOrEmpty(request.Notes))
            {
                order.Notes = request.Notes;
                dirty = true;
            }

            if (dirty)
                await _orderRepository.UpdateAsync(order, cancellationToken);
        }

        private async Task UpdateOrderItemsStatus(int orderId, OrderStatus orderStatus, CancellationToken cancellationToken)
        {
            var orderItems = await _orderItemRepository.GetByOrderIdAsync(orderId, cancellationToken);
            
            var itemStatus = MapOrderStatusToItemStatus(orderStatus);
            
            foreach (var item in orderItems)
            {
                await _orderItemRepository.UpdateStatusAsync(item.Id, itemStatus, cancellationToken);
            }
        }

        private OrderItemStatus MapOrderStatusToItemStatus(OrderStatus orderStatus)
        {
            return orderStatus switch
            {
                OrderStatus.Pending => OrderItemStatus.Pending,
                OrderStatus.Confirmed => OrderItemStatus.Confirmed,
                OrderStatus.Processing => OrderItemStatus.Confirmed,
                OrderStatus.Shipped => OrderItemStatus.Shipped,
                OrderStatus.Delivered => OrderItemStatus.Delivered,
                OrderStatus.Completed => OrderItemStatus.Delivered,
                OrderStatus.Returned => OrderItemStatus.Returned,
                _ => OrderItemStatus.Pending
            };
        }

        private async Task HandleStatusSpecificLogic(Domain.Entities.Order order, UpdateOrderStatusCommand request, CancellationToken cancellationToken)
        {
            switch (request.Status)
            {
                case OrderStatus.Confirmed:
                    await HandleOrderConfirmed(order, cancellationToken);
                    break;
                case OrderStatus.Cancelled:
                    await HandleOrderCancelled(order, cancellationToken);
                    break;
                case OrderStatus.Delivered:
                    await HandleOrderDelivered(order, cancellationToken);
                    break;
                case OrderStatus.Completed:
                    // Nếu admin đẩy thẳng tới Hoàn thành (bỏ qua Delivered) thì vẫn
                    // cộng điểm + sinh bảo hành. Các thao tác này idempotent nên không bị double.
                    await HandleOrderDelivered(order, cancellationToken);
                    break;
            }

            // Thông báo cho khách hàng mỗi khi đơn đổi trạng thái (không áp dụng đơn khách vãng lai).
            await NotifyCustomerStatusChangeAsync(order, request.Status, cancellationToken);
        }

        private async Task NotifyCustomerStatusChangeAsync(
            Domain.Entities.Order order, OrderStatus newStatus, CancellationToken ct)
        {
            if (order.UserId is not int userId) return; // đơn guest — không có tài khoản để nhận

            var body = newStatus switch
            {
                OrderStatus.Confirmed  => "Đơn hàng của bạn đã được xác nhận và đang chuẩn bị.",
                OrderStatus.Processing => "Đơn hàng của bạn đang được xử lý.",
                OrderStatus.Shipped    => string.IsNullOrWhiteSpace(order.TrackingNumber)
                    ? "Đơn hàng của bạn đang được giao."
                    : $"Đơn hàng của bạn đang được giao (mã vận đơn: {order.TrackingNumber}).",
                OrderStatus.Delivered  => "Đơn hàng đã được giao thành công. Cảm ơn bạn đã mua sắm!",
                OrderStatus.Completed  => "Đơn hàng đã hoàn thành. Cảm ơn bạn đã mua sắm tại LaptopShop!",
                OrderStatus.Cancelled  => string.IsNullOrWhiteSpace(order.CancelReason)
                    ? "Đơn hàng của bạn đã bị huỷ."
                    : $"Đơn hàng của bạn đã bị huỷ: {order.CancelReason}",
                OrderStatus.Returned   => "Yêu cầu trả hàng của bạn đã được ghi nhận.",
                OrderStatus.Refunded   => "Đơn hàng của bạn đã được hoàn tiền.",
                _ => $"Đơn hàng của bạn đã chuyển sang trạng thái: {StatusLabelVi(newStatus)}.",
            };

            try
            {
                await _notificationService.SendToUserAsync(userId, new DTOs.SendNotificationRequestDto
                {
                    Title = $"Cập nhật đơn hàng #{order.OrderNumber}",
                    Body  = body,
                    Type  = "Order",
                    Url   = "/account/orders",
                }, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[UpdateStatus] Notify customer failed for Order#{OrderId}", order.Id);
            }
        }

        private static string StatusLabelVi(OrderStatus s) => s switch
        {
            OrderStatus.Pending    => "Chờ xác nhận",
            OrderStatus.Confirmed  => "Đã xác nhận",
            OrderStatus.Processing => "Đang xử lý",
            OrderStatus.Shipped    => "Đang giao",
            OrderStatus.Delivered  => "Đã giao",
            OrderStatus.Completed  => "Hoàn thành",
            OrderStatus.Cancelled  => "Đã huỷ",
            OrderStatus.Returned   => "Đã trả",
            OrderStatus.Refunded   => "Đã hoàn tiền",
            _ => s.ToString(),
        };

        private async Task HandleOrderConfirmed(Domain.Entities.Order order, CancellationToken cancellationToken)
        {
            // TODO: 
            // - Trừ inventory
            // - Gửi email xác nhận
            // - Tạo invoice
        }

        private async Task HandleOrderCancelled(Domain.Entities.Order order, CancellationToken cancellationToken)
        {
            // Kho đã được hoàn theo sổ kho của đơn trong CancelAndReleaseAsync (cùng transaction với đổi trạng thái).
            // Tới đây nghĩa là lời gọi này đã thắng → hoàn tiền ví đúng một lần.
            var isWalletPayment = order.PaymentMethod?.Trim().ToLower() == "wallet";
            if (isWalletPayment && order.IsPaid && order.UserId != null)
            {
                try
                {
                    await _walletService.RefundAsync(
                        order.UserId.Value,
                        order.TotalAmount,
                        order.Id,
                        $"Hoàn tiền đơn hàng #{order.OrderNumber}",
                        cancellationToken);

                    _logger.LogInformation("[UpdateStatus] Refunded {Amount}đ to UserId={UserId} for Order#{OrderId}",
                        order.TotalAmount, order.UserId, order.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[UpdateStatus] Wallet refund failed for Order#{OrderId} — manual intervention required",
                        order.Id);
                }
            }
        }

        private async Task HandleOrderDelivered(Domain.Entities.Order order, CancellationToken cancellationToken)
        {
            // 1. Award điểm loyalty — idempotent
            try
            {
                await _loyaltyService.AwardForDeliveredOrderAsync(order.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Delivered] Loyalty award failed for Order#{OrderId}", order.Id);
            }

            // 2. Sinh phiếu bảo hành cho từng item — idempotent
            try
            {
                await _warrantyService.GenerateForOrderAsync(order.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Delivered] Warranty generation failed for Order#{OrderId}", order.Id);
            }
        }
    }
}
