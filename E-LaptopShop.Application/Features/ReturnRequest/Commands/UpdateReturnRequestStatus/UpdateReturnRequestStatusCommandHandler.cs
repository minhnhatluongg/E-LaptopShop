using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.ReturnRequest.Commands.UpdateReturnRequestStatus
{
    public class UpdateReturnRequestStatusCommandHandler
        : IRequestHandler<UpdateReturnRequestStatusCommand, ReturnRequestDto>
    {
        private static readonly HashSet<string> ValidStatuses =
            new(StringComparer.OrdinalIgnoreCase) { "Approved", "Rejected", "Refunded" };

        private readonly IReturnRequestRepository _repo;
        private readonly IOrderRepository         _orderRepo;
        private readonly IWalletService           _walletService;
        private readonly ILogger<UpdateReturnRequestStatusCommandHandler> _logger;

        public UpdateReturnRequestStatusCommandHandler(
            IReturnRequestRepository repo,
            IOrderRepository orderRepo,
            IWalletService walletService,
            ILogger<UpdateReturnRequestStatusCommandHandler> logger)
        {
            _repo          = repo;
            _orderRepo     = orderRepo;
            _walletService = walletService;
            _logger        = logger;
        }

        public async Task<ReturnRequestDto> Handle(
            UpdateReturnRequestStatusCommand request, CancellationToken cancellationToken)
        {
            if (!ValidStatuses.Contains(request.NewStatus))
                throw new ArgumentException($"Trạng thái '{request.NewStatus}' không hợp lệ.");

            var rr = await _repo.GetByIdAsync(request.ReturnRequestId, cancellationToken)
                ?? throw new KeyNotFoundException($"Return request #{request.ReturnRequestId} không tồn tại.");

            if (rr.Status == request.NewStatus)
                throw new InvalidOperationException($"Yêu cầu đã ở trạng thái '{rr.Status}'.");

            rr.Status     = request.NewStatus;
            rr.ResolvedAt = DateTime.UtcNow;
            rr.ResolvedBy = request.ResolvedBy;
            if (!string.IsNullOrWhiteSpace(request.Notes)) rr.Notes = request.Notes;

            await _repo.UpdateAsync(rr, cancellationToken);

            _logger.LogInformation(
                "[Return] ReturnRequest #{Id} → {Status} by {By}",
                rr.Id, request.NewStatus, request.ResolvedBy);

            // Khi Approved → Refunded: hoàn tiền ví nếu đơn thanh toán bằng wallet
            if (request.NewStatus == "Refunded" && rr.UserId.HasValue)
            {
                var order = await _orderRepo.GetByIdAsync(rr.OrderId, cancellationToken);
                if (order != null
                    && order.IsPaid
                    && order.PaymentMethod?.Trim().ToLower() == "wallet")
                {
                    try
                    {
                        await _walletService.RefundAsync(
                            rr.UserId.Value,
                            order.TotalAmount,
                            order.Id,
                            $"Hoàn tiền yêu cầu #{rr.Id} — đơn #{order.OrderNumber}",
                            cancellationToken);

                        _logger.LogInformation(
                            "[Return] Refunded {Amount} to UserId={UserId} for ReturnRequest#{Id}",
                            order.TotalAmount, rr.UserId, rr.Id);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex,
                            "[Return] Wallet refund failed for ReturnRequest#{Id} — manual intervention required", rr.Id);
                    }
                }
            }

            return new ReturnRequestDto
            {
                Id          = rr.Id,
                OrderId     = rr.OrderId,
                OrderNumber = rr.Order?.OrderNumber ?? $"#{rr.OrderId}",
                OrderItemId = rr.OrderItemId,
                ProductName = rr.OrderItem?.Product?.Name,
                UserId      = rr.UserId,
                UserFullName = rr.User?.FullName,
                Reason      = rr.Reason,
                Status      = rr.Status,
                StatusLabel = MapStatusLabel(rr.Status),
                RequestedAt = rr.RequestedAt,
                ResolvedAt  = rr.ResolvedAt,
                ResolvedBy  = rr.ResolvedBy,
                Notes       = rr.Notes,
            };
        }

        private static string MapStatusLabel(string status) => status switch
        {
            "Pending"  => "Chờ xử lý",
            "Approved" => "Đã duyệt",
            "Rejected" => "Từ chối",
            "Refunded" => "Đã hoàn tiền",
            _          => status,
        };
    }
}
