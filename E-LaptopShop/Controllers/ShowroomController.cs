using E_LaptopShop.Application.Common;
using E_LaptopShop.Application.Features.Showroom.Commands.CreateShowroom;
using E_LaptopShop.Application.Features.Showroom.Commands.DeleteShowroom;
using E_LaptopShop.Application.Features.Showroom.Commands.UpdateShowroom;
using E_LaptopShop.Application.Features.Showroom.Queries.GetActiveShowrooms;
using E_LaptopShop.Application.Features.Showroom.Queries.GetAllShowrooms;
using E_LaptopShop.Application.Features.Showroom.Queries.GetShowroomById;
using E_LaptopShop.Application.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;

namespace E_LaptopShop.Controllers
{
    [ApiController]
    [Route("api/v1/showrooms")]
    public class ShowroomController : ControllerBase
    {
        private readonly IMediator _mediator;
        public ShowroomController(IMediator mediator) => _mediator = mediator;

        // ── Public: showrooms đang hiển thị ────────────────────────────────
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetActive(CancellationToken ct)
        {
            var result = await _mediator.Send(new GetActiveShowroomsQuery(), ct);
            return Ok(ApiResponse<object>.SuccessResponse(result));
        }

        // ── Admin: tất cả (kể cả inactive) ────────────────────────────────
        [HttpGet("all")]
        [HasPermission(Permissions.ShowroomsManage)]
        public async Task<IActionResult> GetAll(CancellationToken ct)
        {
            var result = await _mediator.Send(new GetAllShowroomsQuery(), ct);
            return Ok(ApiResponse<object>.SuccessResponse(result));
        }

        [HttpGet("{id:int}")]
        [HasPermission(Permissions.ShowroomsManage)]
        public async Task<IActionResult> GetById(int id, CancellationToken ct)
        {
            var result = await _mediator.Send(new GetShowroomByIdQuery { Id = id }, ct);
            if (result is null)
                return NotFound(ApiResponse<object>.ErrorResponse("Không tìm thấy showroom."));
            return Ok(ApiResponse<object>.SuccessResponse(result));
        }

        // ── Admin: tạo mới ─────────────────────────────────────────────────
        [HttpPost]
        [HasPermission(Permissions.ShowroomsManage)]
        public async Task<IActionResult> Create([FromBody] CreateShowroomCommand command, CancellationToken ct)
        {
            var result = await _mediator.Send(command, ct);
            return Ok(ApiResponse<object>.SuccessResponse(result, "Showroom đã được tạo."));
        }

        // ── Admin: cập nhật ────────────────────────────────────────────────
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.ShowroomsManage)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateShowroomCommand command, CancellationToken ct)
        {
            command.Id = id;
            var result = await _mediator.Send(command, ct);
            return Ok(ApiResponse<object>.SuccessResponse(result, "Cập nhật thành công."));
        }

        // ── Admin: xóa ─────────────────────────────────────────────────────
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.ShowroomsManage)]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            await _mediator.Send(new DeleteShowroomCommand { Id = id }, ct);
            return Ok(ApiResponse<object>.SuccessResponse(null, "Đã xóa showroom."));
        }
    }
}
