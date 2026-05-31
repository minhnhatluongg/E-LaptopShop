using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.Orders.Commands.CancelOrder
{
    public class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, OrderDto>
    {
        private readonly IOrderRepository      _orderRepository;
        private readonly IOrderItemRepository  _orderItemRepository;
        private readonly IInventoryService     _inventoryService;
        private readonly IWalletService        _walletService;
        private readonly IMapper               _mapper;
        private readonly ILogger<CancelOrderCommandHandler> _logger;

        public CancelOrderCommandHandler(
            IOrderRepository orderRepository,
            IOrderItemRepository orderItemRepository,
            IInventoryService inventoryService,
            IWalletService walletService,
            IMapper mapper,
            ILogger<CancelOrderCommandHandler> logger)
        {
            _orderRepository     = orderRepository;
            _orderItemRepository = orderItemRepository;
            _inventoryService    = inventoryService;
            _walletService       = walletService;
            _mapper              = mapper;
            _logger              = logger;
        }

        public async Task<OrderDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
        {
            // 1. Lấy order + kiểm tra tồn tại
            var order = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
            if (order == null)
                throw new KeyNotFoundException($"Order with ID {request.OrderId} not found");

            // 2. Kiểm tra quyền hủy
            if (!request.IsAdminCancel && order.UserId != request.UserId)
                throw new UnauthorizedAccessException("Bạn không có quyền hủy đơn hàng này.");

            // 3. Kiểm tra có thể hủy không
            var canCancel = await _orderRepository.CanCancelAsync(request.OrderId, cancellationToken);
            if (!canCancel)
            {
                var currentStatus = Enum.Parse<OrderStatus>(order.Status);
                throw new InvalidOperationException(
                    $"Không thể hủy đơn hàng ở trạng thái {currentStatus}.");
            }

            // 4. Cập nhật trạng thái order → Cancelled
            var reason      = string.IsNullOrWhiteSpace(request.Reason) ? "Người dùng yêu cầu hủy" : request.Reason;
            order.Status    = OrderStatus.Cancelled.ToString();
            order.Notes     = string.IsNullOrEmpty(order.Notes)
                ? $"Cancelled: {reason}"
                : $"{order.Notes}\nCancelled: {reason}";
            order.UpdatedAt = DateTime.UtcNow;
            order.UpdatedBy = request.UserId.ToString();
            await _orderRepository.UpdateAsync(order, cancellationToken);

            _logger.LogInformation("[Cancel] Order #{Id} cancelled by User={UserId} Reason={Reason}",
                order.Id, request.UserId, reason);

            // 5. Hoàn kho cho từng item
            await RestoreInventoryAsync(order.Id, order.OrderNumber, cancellationToken);

            // 6. Hoàn tiền ví nếu đã thanh toán qua ví
            await RefundWalletIfPaidAsync(order, cancellationToken);

            var updatedOrder = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
            return _mapper.Map<OrderDto>(updatedOrder);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private async Task RestoreInventoryAsync(int orderId, string orderNumber, CancellationToken ct)
        {
            IEnumerable<Domain.Entities.OrderItem> items;
            try
            {
                items = await _orderItemRepository.GetByOrderIdAsync(orderId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Cancel] Không lấy được order items cho #{OrderId}", orderId);
                return;
            }

            foreach (var item in items)
            {
                var (ok, newStock, msg) = await _inventoryService.AddStockAsync(
                    item.ProductId,
                    item.Quantity,
                    orderId,
                    $"Hoàn kho — hủy đơn #{orderNumber}",
                    ct);

                if (ok)
                    _logger.LogInformation("[Cancel] Restored stock ProductId={ProductId} Qty={Qty} NewStock={Stock}",
                        item.ProductId, item.Quantity, newStock);
                else
                    _logger.LogWarning("[Cancel] Restore stock failed ProductId={ProductId}: {Msg}",
                        item.ProductId, msg);
            }
        }

        private async Task RefundWalletIfPaidAsync(Domain.Entities.Order order, CancellationToken ct)
        {
            var isWalletPayment = order.PaymentMethod?.Trim().ToLower() == "wallet";
            if (!isWalletPayment || !order.IsPaid || order.UserId == null)
                return;

            try
            {
                await _walletService.RefundAsync(
                    order.UserId.Value,
                    order.TotalAmount,
                    order.Id,
                    $"Hoàn tiền đơn hàng #{order.OrderNumber}",
                    ct);

                _logger.LogInformation("[Cancel] Refunded {Amount}đ to UserId={UserId} for Order#{OrderId}",
                    order.TotalAmount, order.UserId, order.Id);
            }
            catch (Exception ex)
            {
                // Log nhưng không block — Admin có thể xử lý manual
                _logger.LogError(ex, "[Cancel] Wallet refund failed for Order#{OrderId} — manual intervention required",
                    order.Id);
            }
        }
    }
}
