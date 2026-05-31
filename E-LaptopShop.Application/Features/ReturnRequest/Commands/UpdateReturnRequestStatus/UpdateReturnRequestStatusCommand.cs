using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.ReturnRequest.Commands.UpdateReturnRequestStatus
{
    /// <summary>
    /// Admin duyệt / từ chối / xác nhận đã hoàn tiền yêu cầu hoàn trả.
    /// Status hợp lệ: Approved | Rejected | Refunded
    /// </summary>
    public class UpdateReturnRequestStatusCommand : IRequest<ReturnRequestDto>
    {
        public int    ReturnRequestId { get; set; }
        public string NewStatus       { get; set; } = null!;  // Approved | Rejected | Refunded
        public string ResolvedBy      { get; set; } = null!;
        public string? Notes          { get; set; }
    }
}
