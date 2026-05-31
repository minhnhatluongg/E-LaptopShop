using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.ReturnRequest.Commands.CreateReturnRequest
{
    public class CreateReturnRequestCommandHandler
        : IRequestHandler<CreateReturnRequestCommand, ReturnRequestDto>
    {
        private readonly IReturnRequestRepository _repo;
        private readonly IOrderRepository         _orderRepo;
        private readonly ILogger<CreateReturnRequestCommandHandler> _logger;

        public CreateReturnRequestCommandHandler(
            IReturnRequestRepository repo,
            IOrderRepository orderRepo,
            ILogger<CreateReturnRequestCommandHandler> logger)
        {
            _repo      = repo;
            _orderRepo = orderRepo;
            _logger    = logger;
        }

        public async Task<ReturnRequestDto> Handle(
            CreateReturnRequestCommand request, CancellationToken cancellationToken)
        {
            var order = await _orderRepo.GetByIdAsync(request.OrderId, cancellationToken)
                ?? throw new KeyNotFoundException($"Đơn hàng #{request.OrderId} không tồn tại.");

            if (order.UserId != request.UserId)
                throw new UnauthorizedAccessException("Bạn không có quyền yêu cầu hoàn trả đơn hàng này.");

            // Chỉ cho phép hoàn trả khi đã giao hàng
            var allowedStatuses = new[] { OrderStatus.Delivered.ToString(), OrderStatus.Completed.ToString() };
            if (!allowedStatuses.Contains(order.Status))
                throw new InvalidOperationException(
                    $"Không thể yêu cầu hoàn trả đơn hàng ở trạng thái '{order.Status}'.");

            var entity = new Domain.Entities.ReturnRequest
            {
                OrderId     = request.OrderId,
                OrderItemId = request.OrderItemId,
                UserId      = request.UserId,
                Reason      = request.Reason.Trim(),
                Status      = "Pending",
                RequestedAt = DateTime.UtcNow,
            };

            var created = await _repo.CreateAsync(entity, cancellationToken);

            _logger.LogInformation(
                "[Return] Created ReturnRequest #{Id} for Order#{OrderId} by User={UserId}",
                created.Id, request.OrderId, request.UserId);

            return MapToDto(created, order.OrderNumber);
        }

        private static ReturnRequestDto MapToDto(Domain.Entities.ReturnRequest r, string orderNumber) => new()
        {
            Id           = r.Id,
            OrderId      = r.OrderId,
            OrderNumber  = orderNumber,
            OrderItemId  = r.OrderItemId,
            UserId       = r.UserId,
            Reason       = r.Reason,
            Status       = r.Status,
            StatusLabel  = MapStatusLabel(r.Status),
            RequestedAt  = r.RequestedAt,
            ResolvedAt   = r.ResolvedAt,
            ResolvedBy   = r.ResolvedBy,
            Notes        = r.Notes,
        };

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
