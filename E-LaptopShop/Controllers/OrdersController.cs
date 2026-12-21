using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.Orders.Commands.CancelOrder;
using E_LaptopShop.Application.Features.Orders.Commands.CreateGuestOrder;
using E_LaptopShop.Application.Features.Orders.Commands.CreateOrder;
using E_LaptopShop.Application.Features.Orders.Commands.UpdateOrderStatus;
using E_LaptopShop.Application.Features.Orders.Queries.GetOrderById;
using E_LaptopShop.Application.Features.Orders.Queries.GetOrders;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Domain.Enums;
using E_LaptopShop.Helpers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    [Authorize]
    public class OrdersController : ApiV1ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly E_LaptopShop.Application.Services.Interfaces.IPermissionService _permissions;

        /// <summary>Trạng thái mà nhân viên chỉ có quyền "Đóng gói & giao hàng" (orders.fulfill) được chuyển sang.</summary>
        private static readonly OrderStatus[] FulfillmentStatuses =
            { OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered };

        public OrdersController(IMediator mediator, E_LaptopShop.Application.Services.Interfaces.IPermissionService permissions)
        {
            _mediator = mediator;
            _permissions = permissions;
        }

        /// <summary>
        /// 🔓 [GUEST] Tạo đơn hàng cho khách chưa đăng nhập.
        /// Body chứa thông tin liên hệ + danh sách items (từ guest_cart localStorage).
        /// </summary>
        [HttpPost("guest")]
        [AllowAnonymous]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<OrderDto>>> CreateGuestOrder(
            [FromBody] CreateGuestOrderCommand command,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
        {
            try
            {
                command.IdempotencyKey = idempotencyKey;
                var order = await _mediator.Send(command);
                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Đặt hàng thành công"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// Tạo đơn hàng mới từ giỏ hàng hoặc danh sách sản phẩm
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ApiResponse<OrderDto>>> CreateOrder(
            [FromBody] CreateOrderCommand command,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
        {
            try
            {
                command.UserId = GetUserId();
                command.IdempotencyKey = idempotencyKey;
                var order = await _mediator.Send(command);

                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Order created successfully"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// Lấy danh sách đơn hàng của user hiện tại (có phân trang)
        /// </summary>
        [HttpGet("my-orders")]
        public async Task<ActionResult<ApiResponse<PagedResult<OrderSummaryDto>>>> GetMyOrders(
            [FromQuery] OrderStatus? status = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10)
        {
            try
            {
                var query = new GetOrdersQuery
                {
                    UserId   = GetUserId(),
                    Status   = status,
                    Page     = page,
                    PageSize = pageSize
                };

                var result = await _mediator.Send(query);
                return Ok(ApiResponse<PagedResult<OrderSummaryDto>>.SuccessResponse(result, "Orders retrieved successfully"));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<PagedResult<OrderSummaryDto>>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// Lấy chi tiết đơn hàng theo ID
        /// </summary>
        [HttpGet("{orderId}")]
        public async Task<ActionResult<ApiResponse<OrderDto>>> GetOrderById(int orderId)
        {
            try
            {
                var query = new GetOrderByIdQuery
                {
                    OrderId = orderId,
                    UserId = GetUserId()
                };

                var order = await _mediator.Send(query);
                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Order retrieved successfully"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// Hủy đơn hàng (chỉ cho đơn hàng ở trạng thái Pending hoặc Confirmed)
        /// </summary>
        [HttpPost("{orderId}/cancel")]
        public async Task<ActionResult<ApiResponse<OrderDto>>> CancelOrder(int orderId, [FromBody] CancelOrderRequest request)
        {
            try
            {
                var command = new CancelOrderCommand
                {
                    OrderId = orderId,
                    UserId = GetUserId(),
                    Reason = request.Reason,
                    IsAdminCancel = false
                };

                var order = await _mediator.Send(command);
                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Order cancelled successfully"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// [ADMIN] Lấy tất cả đơn hàng với filter + phân trang
        /// </summary>
        [HttpGet("admin/all")]
        [HasPermission(Permissions.OrdersView)]
        public async Task<ActionResult<ApiResponse<PagedResult<OrderSummaryDto>>>> GetAllOrders(
            [FromQuery] OrderStatus? status = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] string? search = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 15)
        {
            try
            {
                var query = new GetOrdersQuery
                {
                    Status     = status,
                    FromDate   = fromDate,
                    ToDate     = toDate,
                    SearchTerm = search,
                    Page       = page,
                    PageSize   = pageSize
                };

                var result = await _mediator.Send(query);
                return Ok(ApiResponse<PagedResult<OrderSummaryDto>>.SuccessResponse(result, "Orders retrieved successfully"));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<PagedResult<OrderSummaryDto>>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// [ADMIN] Cập nhật trạng thái đơn hàng
        /// </summary>
        [HttpPut("admin/{orderId}/status")]
        [HasPermission(Permissions.OrdersManage, Permissions.OrdersFulfill)]
        public async Task<ActionResult<ApiResponse<OrderDto>>> UpdateOrderStatus(int orderId, [FromBody] UpdateOrderStatusRequest request)
        {
            if (!FulfillmentStatuses.Contains(request.Status)
                && !await _permissions.HasAnyPermissionAsync(GetUserId(), new[] { Permissions.OrdersManage }))
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<OrderDto>.ErrorResponse(
                    "Bạn chỉ được chuyển đơn sang Đang xử lý, Đang giao hoặc Đã giao. Xác nhận/hủy/hoàn tiền cần quyền \"Xử lý đơn hàng\"."));
            }

            try
            {
                var command = new UpdateOrderStatusCommand
                {
                    OrderId = orderId,
                    Status = request.Status,
                    Notes = request.Notes,
                    UpdatedBy = GetUserId().ToString(),
                    TrackingNumber = request.TrackingNumber,
                    EstimatedDelivery = request.EstimatedDelivery,
                    CancelReason = request.CancelReason
                };

                var order = await _mediator.Send(command);
                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Order status updated successfully"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// [ADMIN] Hủy đơn hàng (admin có thể hủy ở nhiều trạng thái hơn)
        /// </summary>
        [HttpPost("admin/{orderId}/cancel")]
        [HasPermission(Permissions.OrdersManage)]
        public async Task<ActionResult<ApiResponse<OrderDto>>> AdminCancelOrder(int orderId, [FromBody] CancelOrderRequest request)
        {
            try
            {
                var command = new CancelOrderCommand
                {
                    OrderId = orderId,
                    UserId = GetUserId(),
                    Reason = request.Reason,
                    IsAdminCancel = true
                };

                var order = await _mediator.Send(command);
                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Order cancelled successfully"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        /// <summary>
        /// [ADMIN] Lấy chi tiết đơn hàng (admin có thể xem mọi đơn)
        /// </summary>
        [HttpGet("admin/{orderId}")]
        [HasPermission(Permissions.OrdersView)]
        public async Task<ActionResult<ApiResponse<OrderDto>>> AdminGetOrderById(int orderId)
        {
            try
            {
                var query = new GetOrderByIdQuery
                {
                    OrderId = orderId,
                    UserId = null // Admin can view any order
                };

                var order = await _mediator.Send(query);
                return Ok(ApiResponse<OrderDto>.SuccessResponse(order, "Order retrieved successfully"));
            }
            catch (AppException) { throw; } // 409/422 có errorCode → ExceptionHandler toàn cục
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                return BadRequest(ApiResponse<OrderDto>.ErrorResponse(ex.Message));
            }
        }

        private int GetUserId()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                throw new UnauthorizedAccessException("User not authenticated");
            }
            return userId;
        }
    }

    // Request DTOs
    public class CancelOrderRequest
    {
        public string? Reason { get; set; }
    }

    public class UpdateOrderStatusRequest
    {
        public OrderStatus Status { get; set; }
        public string? Notes { get; set; }
        public string? TrackingNumber { get; set; }
        public DateTime? EstimatedDelivery { get; set; }
        public string? CancelReason { get; set; }
    }
}
