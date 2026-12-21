using E_LaptopShop.Application.Common;
using E_LaptopShop.Application.Features.ReturnRequest.Commands.CreateReturnRequest;
using E_LaptopShop.Application.Features.ReturnRequest.Commands.UpdateReturnRequestStatus;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Domain.Repositories;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    [ApiController]
    [Route("api/v1/return-requests")]
    [Authorize]
    public class ReturnRequestController : ControllerBase
    {
        private readonly IMediator                 _mediator;
        private readonly IReturnRequestRepository  _repo;

        public ReturnRequestController(IMediator mediator, IReturnRequestRepository repo)
        {
            _mediator = mediator;
            _repo     = repo;
        }

        // ── User: tạo yêu cầu hoàn trả ─────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] CreateReturnRequestCommand command, CancellationToken ct)
        {
            command.UserId = GetUserId();
            var result = await _mediator.Send(command, ct);
            return Ok(ApiResponse<object>.SuccessResponse(result, "Yêu cầu hoàn trả đã được ghi nhận."));
        }

        // ── User: xem yêu cầu hoàn trả của mình ───────────────────────────
        [HttpGet("my")]
        public async Task<IActionResult> GetMine(CancellationToken ct)
        {
            var userId = GetUserId();
            var list   = await _repo.GetByUserIdAsync(userId, ct);
            return Ok(ApiResponse<object>.SuccessResponse(list));
        }

        // ── Admin: xem tất cả yêu cầu hoàn trả ────────────────────────────
        [HttpGet]
        [HasPermission(Permissions.ReturnsManage)]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? status,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken ct = default)
        {
            var list = await _repo.GetAllAsync(status, page, pageSize, ct);
            return Ok(ApiResponse<object>.SuccessResponse(list));
        }

        // ── Admin: cập nhật trạng thái yêu cầu ────────────────────────────
        [HttpPut("{id:int}/status")]
        [HasPermission(Permissions.ReturnsManage)]
        public async Task<IActionResult> UpdateStatus(
            int id,
            [FromBody] UpdateReturnRequestStatusCommand command,
            CancellationToken ct)
        {
            command.ReturnRequestId = id;
            command.ResolvedBy      = User.Identity?.Name ?? GetUserId().ToString();
            var result = await _mediator.Send(command, ct);
            return Ok(ApiResponse<object>.SuccessResponse(result, "Cập nhật trạng thái thành công."));
        }

        // ── Helper ─────────────────────────────────────────────────────────
        private int GetUserId()
        {
            var claim = User.FindFirst("sub")
                     ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            return int.TryParse(claim?.Value, out var id) ? id : 0;
        }
    }
}
