using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.Roles.Command.CreateRole;
using E_LaptopShop.Application.Features.Roles.Command.DeleteRole;
using E_LaptopShop.Application.Features.Roles.Command.UpdateRole;
using E_LaptopShop.Application.Features.Roles.Queries.GetAllRoles;
using E_LaptopShop.Application.Features.Roles.Queries.GetRoleById;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Helpers;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using E_LaptopShop.Authorization;
using E_LaptopShop.Domain.Constants;
using Microsoft.AspNetCore.Authorization;

namespace E_LaptopShop.Controllers
{
    [Authorize]
    [Tags(ApiTags.Admin)]
    public class RolesController : ApiV1ControllerBase
    {
        private readonly IMediator _mediator;
        public string EntityName => "Role";
        public RolesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("GetAllRoles")]
        [HasPermission(Permissions.RolesView, Permissions.RolesManage, Permissions.UsersManage, Permissions.CustomersView)]
        public async Task<ActionResult<ApiResponse<IEnumerable<RoleDto>>>> GetAllRoles([FromQuery] GetAllRolesQuery query)
        {
            var roles = await _mediator.Send(query);
            return Ok(ApiResponse<IEnumerable<RoleDto>>.SuccessResponse(roles));
        }

        [HttpGet("GetRoleById/{id}")]
        [HasPermission(Permissions.RolesView, Permissions.RolesManage, Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<RoleDto>>> GetById(int id)
        {
            var role = await _mediator.Send(new GetRoleById { Id = id });
            return Ok(ApiResponse<RoleDto>.SuccessResponse(role));
        }

        [HttpPost("CreateRole")]
        [HasPermission(Permissions.RolesManage)]
        public async Task<ActionResult<ApiResponse<RoleDto>>> Create([FromBody] CreateRoleCommand command)
        {
            var role = await _mediator.Send(command);
            return CreatedAtAction(
                nameof(GetById),
                new { id = role.Id }, 
                ApiResponse<RoleDto>.SuccessResponse(role,$"{EntityName} created successfully"));
        }

        [HttpPut("UpdateRole/{id}")]
        [HasPermission(Permissions.RolesManage)]
        public async Task<ActionResult<ApiResponse<RoleDto>>> Update(int id, [FromBody] UpdateRoleCommand command)
        {
            command.Id = id;
            var role = await _mediator.Send(command);
            return Ok(ApiResponse<RoleDto>.SuccessResponse(role, $"{EntityName} updated successfully"));
        }

        [HttpDelete("DeleteRole/{id}")]
        [HasPermission(Permissions.RolesManage)]
        public async Task<ActionResult<ApiResponse<RoleDto>>> Delete (int id)
        {
            var role = await _mediator.Send(new DeleteRoleCommand { Id = id });
            return Ok(ApiResponse<int>.SuccessResponse(role, $"{EntityName} deleted successfully"));
        }
    }
}
