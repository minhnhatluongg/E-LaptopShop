using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.Orders.Commands.CancelOrder
{
    /// <summary>
    /// Hủy đơn (khách hoặc admin). Đổi trạng thái có điều kiện + hoàn kho theo sổ kho trong một transaction,
    /// nên hủy hai lần / hủy đồng thời chỉ có một lần thắng: không hoàn kho hai lần, không hoàn tiền ví hai lần.
    /// </summary>
    public class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, OrderDto>
    {
        /// <summary>Giữ quy tắc cũ của CanCancelAsync: chỉ hủy được khi đang chờ xác nhận hoặc đã xác nhận.</summary>
        private static readonly string[] CancellableStatuses =
            { OrderStatus.Pending.ToString(), OrderStatus.Confirmed.ToString() };

        private readonly IOrderRepository        _orderRepository;
        private readonly IOrderHistoryRepository _historyRepository;
        private readonly IOrderPlacementService  _placement;
        private readonly IWalletService          _walletService;
        private readonly IMapper                 _mapper;
        private readonly ILogger<CancelOrderCommandHandler> _logger;

        public CancelOrderCommandHandler(
            IOrderRepository orderRepository,
            IOrderHistoryRepository historyRepository,
            IOrderPlacementService placement,
            IWalletService walletService,
            IMapper mapper,
            ILogger<CancelOrderCommandHandler> logger)
        {
            _orderRepository   = orderRepository;
            _historyRepository = historyRepository;
            _placement         = placement;
            _walletService     = walletService;
            _mapper            = mapper;
            _logger            = logger;
        }

        public async Task<OrderDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
        {
            var order = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
            if (order == null)
                throw new KeyNotFoundException($"Order with ID {request.OrderId} not found");

            if (!request.IsAdminCancel && order.UserId != request.UserId)
                throw new UnauthorizedAccessException("Bạn không có quyền hủy đơn hàng này.");

            var oldStatus = order.Status;
            var reason    = string.IsNullOrWhiteSpace(request.Reason) ? "Người dùng yêu cầu hủy" : request.Reason.Trim();
            var won = await _placement.CancelAndReleaseAsync(
                request.OrderId, CancellableStatuses, request.UserId.ToString(),
                appendNote:  $"Cancelled: {reason}",
                releaseNote: $"Hoàn kho — hủy đơn #{order.OrderNumber}",
                cancelReason: reason,
                ct: cancellationToken);

            if (!won)
            {
                // Trạng thái hiện tại sau khi yêu cầu khác đã đổi (thực thể đã được nạp lại)
                var fresh = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
                throw new InvalidOperationException(
                    $"Không thể hủy đơn hàng ở trạng thái {fresh?.Status ?? oldStatus}.");
            }

            _logger.LogInformation("[Cancel] Order #{Id} cancelled by User={UserId} Reason={Reason}",
                order.Id, request.UserId, reason);

            try
            {
                await _historyRepository.AddAsync(new Domain.Entities.OrderHistory
                {
                    OrderId   = order.Id,
                    OldStatus = oldStatus,
                    NewStatus = OrderStatus.Cancelled.ToString(),
                    ChangedAt = DateTime.UtcNow,
                    ChangedBy = request.UserId.ToString(),
                    Notes     = reason,
                }, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Cancel] Ghi lịch sử trạng thái thất bại cho Order#{OrderId}", order.Id);
            }

            // Chỉ lời gọi thắng mới tới đây → hoàn tiền ví đúng một lần
            await RefundWalletIfPaidAsync(order, cancellationToken);

            var updatedOrder = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);
            return _mapper.Map<OrderDto>(updatedOrder);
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
