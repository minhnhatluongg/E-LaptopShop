using AutoMapper;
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
        private readonly IInventoryService       _inventoryService;
        private readonly IWalletService          _walletService;
        private readonly ILoyaltyService         _loyaltyService;
        private readonly IWarrantyService        _warrantyService;
        private readonly IMapper                 _mapper;
        private readonly ILogger<UpdateOrderStatusCommandHandler> _logger;

        public UpdateOrderStatusCommandHandler(
            IOrderRepository orderRepository,
            IOrderItemRepository orderItemRepository,
            IOrderHistoryRepository historyRepository,
            IInventoryService inventoryService,
            IWalletService walletService,
            ILoyaltyService loyaltyService,
            IWarrantyService warrantyService,
            IMapper mapper,
            ILogger<UpdateOrderStatusCommandHandler> logger)
        {
            _orderRepository     = orderRepository;
            _orderItemRepository = orderItemRepository;
            _historyRepository   = historyRepository;
            _inventoryService    = inventoryService;
            _walletService       = walletService;
            _loyaltyService      = loyaltyService;
            _warrantyService     = warrantyService;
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

            // Cập nhật order status
            order = await _orderRepository.UpdateStatusAsync(request.OrderId, request.Status, request.UpdatedBy, cancellationToken);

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
            var validTransitions = new Dictionary<OrderStatus, List<OrderStatus>>
            {
                [OrderStatus.Pending] = new() { OrderStatus.Confirmed, OrderStatus.Cancelled },
                [OrderStatus.Confirmed] = new() { OrderStatus.Processing, OrderStatus.Cancelled },
                [OrderStatus.Processing] = new() { OrderStatus.Shipped, OrderStatus.Cancelled },
                [OrderStatus.Shipped] = new() { OrderStatus.Delivered },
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
                        order.Notes = string.IsNullOrEmpty(order.Notes)
                            ? $"Tracking: {request.TrackingNumber}"
                            : $"{order.Notes}\nTracking: {request.TrackingNumber}";
                        if (request.EstimatedDelivery.HasValue)
                            order.Notes += $" | Dự kiến giao: {request.EstimatedDelivery:dd/MM/yyyy}";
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
                        order.Notes = string.IsNullOrEmpty(order.Notes)
                            ? $"Lý do hủy: {request.CancelReason}"
                            : $"{order.Notes}\nLý do hủy: {request.CancelReason}";
                        dirty = true;
                    }
                    break;
            }

            if (!string.IsNullOrEmpty(request.Notes) && request.Status != OrderStatus.Shipped && request.Status != OrderStatus.Cancelled)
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
            }
        }

        private async Task HandleOrderConfirmed(Domain.Entities.Order order, CancellationToken cancellationToken)
        {
            // TODO: 
            // - Trừ inventory
            // - Gửi email xác nhận
            // - Tạo invoice
        }

        private async Task HandleOrderCancelled(Domain.Entities.Order order, CancellationToken cancellationToken)
        {
            // Hoàn kho cho từng item
            var items = await _orderItemRepository.GetByOrderIdAsync(order.Id, cancellationToken);
            foreach (var item in items)
            {
                var (ok, newStock, msg) = await _inventoryService.AddStockAsync(
                    item.ProductId,
                    item.Quantity,
                    order.Id,
                    $"Hoàn kho — Admin hủy đơn #{order.OrderNumber}",
                    cancellationToken);

                if (ok)
                    _logger.LogInformation("[UpdateStatus] Restored stock ProductId={ProductId} Qty={Qty} NewStock={Stock}",
                        item.ProductId, item.Quantity, newStock);
                else
                    _logger.LogWarning("[UpdateStatus] Restore stock failed ProductId={ProductId}: {Msg}",
                        item.ProductId, msg);
            }

            // Hoàn tiền ví nếu đã thanh toán qua ví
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
