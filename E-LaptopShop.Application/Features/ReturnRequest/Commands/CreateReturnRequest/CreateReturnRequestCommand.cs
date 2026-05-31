using E_LaptopShop.Application.DTOs;
using MediatR;

namespace E_LaptopShop.Application.Features.ReturnRequest.Commands.CreateReturnRequest
{
    public class CreateReturnRequestCommand : IRequest<ReturnRequestDto>
    {
        public int    UserId      { get; set; }
        public int    OrderId     { get; set; }
        public int?   OrderItemId { get; set; }  // null = hoàn toàn bộ đơn
        public string Reason      { get; set; } = null!;
    }
}
