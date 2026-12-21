using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.User.Commands.ChangeActiveUser;
using E_LaptopShop.Application.Features.User.Commands.CreateUser;
using E_LaptopShop.Application.Features.User.Commands.DeleteUser;
using E_LaptopShop.Application.Features.User.Commands.UpdateUser;
using E_LaptopShop.Application.Features.User.Queries.CheckEmailExistsQuery;
using E_LaptopShop.Application.Features.User.Queries.GetAllUsersQuery;
using E_LaptopShop.Application.Features.User.Queries.GetPagedUsersQuery;
using E_LaptopShop.Application.Features.User.Queries.GetUserByEmailQuery;
using E_LaptopShop.Application.Features.User.Queries.GetUserByIdQuery;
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
    public class UsersController : ApiV1ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ILogger<UsersController> _logger;
        private readonly E_LaptopShop.Application.Services.Interfaces.IPermissionService _permissions;
        private readonly E_LaptopShop.Application.Services.Interfaces.IAuditLogger _audit;
        public string EntityName => "User";

        public UsersController(
            IMediator mediator,
            ILogger<UsersController> logger,
            E_LaptopShop.Application.Services.Interfaces.IPermissionService permissions,
            E_LaptopShop.Application.Services.Interfaces.IAuditLogger audit)
        {
            _mediator = mediator;
            _logger = logger;
            _permissions = permissions;
            _audit = audit;
        }

        /// <summary>
        /// Lấy danh sách tất cả người dùng với các bộ lọc tùy chọn
        /// </summary>
        [HttpGet("GetAllUsers")]
        [HasPermission(Permissions.CustomersView, Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<IEnumerable<UserDto>>>> GetAllUsers([FromQuery] GetAllUsersQuery query)
        {
            try
            {
                var users = await _mediator.Send(query);
                return Ok(ApiResponse<IEnumerable<UserDto>>.SuccessResponse(users));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while getting all users");
                return StatusCode(500, ApiResponse<IEnumerable<UserDto>>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Lấy thông tin người dùng theo ID
        /// </summary>
        [HttpGet("GetUserById/{id}")]
        [HasPermission(Permissions.CustomersView, Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<UserDto>>> GetById(int id)
        {
            try
            {
                var user = await _mediator.Send(new GetUserByIdQuery { Id = id });
                return Ok(ApiResponse<UserDto>.SuccessResponse(user));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<UserDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while getting user {id}");
                return StatusCode(500, ApiResponse<UserDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Lấy thông tin người dùng theo email
        /// </summary>
        [HttpGet("GetUserByEmail")]
        [HasPermission(Permissions.CustomersView, Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<UserDto>>> GetByEmail([FromQuery] string email)
        {
            try
            {
                var user = await _mediator.Send(new GetUserByEmailQuery { Email = email });
                return Ok(ApiResponse<UserDto>.SuccessResponse(user));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<UserDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while getting user by email {email}");
                return StatusCode(500, ApiResponse<UserDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Lấy danh sách người dùng có phân trang
        /// </summary>
        [HttpGet("GetPagedUsers")]
        [HasPermission(Permissions.CustomersView, Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<PagedResult<UserDto>>>> GetPagedUsers([FromQuery] GetPagedUsersQuery query)
        {
            try
            {
                var result = await _mediator.Send(query);
                return Ok(ApiResponse<PagedResult<UserDto>>.SuccessResponse(result));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while getting paged users");
                return StatusCode(500, ApiResponse<PagedResult<UserDto>>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Kiểm tra xem email đã tồn tại chưa
        /// </summary>
        [HttpGet("CheckEmailExists")]
        [HasPermission(Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<bool>>> CheckEmailExists([FromQuery] string email, [FromQuery] int? excludeId = null)
        {
            try
            {
                var query = new CheckEmailExistsQuery { Email = email, ExcludeId = excludeId };
                var exists = await _mediator.Send(query);
                return Ok(ApiResponse<bool>.SuccessResponse(exists));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error checking if email exists: {email}");
                return StatusCode(500, ApiResponse<bool>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Tạo người dùng mới
        /// </summary>
        [HttpPost("CreateUser")]
        [HasPermission(Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<UserDto>>> Create([FromBody] CreateUserCommand command)
        {
            // Chặn leo thang quyền: gán Super Admin / vai trò quản trị cần quyền tương ứng
            await _permissions.EnsureCanManageUserAsync(User.GetUserIdOrZero(), null, command.RoleId, changesAccess: false);
            try
            {
                command.CreatedBy = User.GetUserIdOrZero().ToString();
                var user = await _mediator.Send(command);
                await _audit.LogAsync("User", user.Id.ToString(), "CREATE", newValues: new { user.Email, roleId = command.RoleId });
                return CreatedAtAction(
                    nameof(GetById),
                    new { id = user.Id },
                    ApiResponse<UserDto>.SuccessResponse(user, $"{EntityName} created successfully"));
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Email"))
            {
                return BadRequest(ApiResponse<UserDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while creating user");
                return StatusCode(500, ApiResponse<UserDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Cập nhật thông tin người dùng
        /// </summary>
        [HttpPut("UpdateUser/{id}")]
        [HasPermission(Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<UserDto>>> Update(int id, [FromBody] UpdateUserCommand command)
        {
            await _permissions.EnsureCanManageUserAsync(User.GetUserIdOrZero(), id, command.RoleId,
                changesAccess: command.IsActive == false);
            command.UpdatedBy = User.GetUserIdOrZero().ToString();
            try
            {
                if (id != command.Id)
                    return BadRequest(ApiResponse<UserDto>.ErrorResponse("ID mismatch"));

                var user = await _mediator.Send(command);
                _permissions.InvalidateUser(id);
                if (command.RoleId.HasValue || command.IsActive.HasValue)
                {
                    await _audit.LogAsync("User", id.ToString(), "UPDATE", newValues: new { roleId = command.RoleId, isActive = command.IsActive });
                }
                return Ok(ApiResponse<UserDto>.SuccessResponse(user, $"{EntityName} updated successfully"));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<UserDto>.ErrorResponse(ex.Message));
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Email"))
            {
                return BadRequest(ApiResponse<UserDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while updating user {id}");
                return StatusCode(500, ApiResponse<UserDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Xóa người dùng
        /// </summary>
        [HttpDelete("DeleteUser/{id}")]
        [HasPermission(Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<int>>> Delete(int id)
        {
            await _permissions.EnsureCanManageUserAsync(User.GetUserIdOrZero(), id, null, changesAccess: true);
            try
            {
                var result = await _mediator.Send(new DeleteUserCommand { Id = id });
                _permissions.InvalidateUser(id);
                return Ok(ApiResponse<int>.SuccessResponse(result, $"{EntityName} deleted successfully"));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<int>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while deleting user {id}");
                return StatusCode(500, ApiResponse<int>.ErrorResponse("An error occurred while processing your request"));
            }
        }

        /// <summary>
        /// Thay đổi trạng thái kích hoạt của người dùng
        /// </summary>
        [HttpPut("ChangeUserStatus/{id}")]
        [HasPermission(Permissions.UsersManage)]
        public async Task<ActionResult<ApiResponse<UserDto>>> ChangeStatus(int id, [FromBody] bool isActive)
        {
            await _permissions.EnsureCanManageUserAsync(User.GetUserIdOrZero(), id, null, changesAccess: true);
            try
            {
                var command = new ChangeUserStatusCommand { Id = id, IsActive = isActive };
                var user = await _mediator.Send(command);
                _permissions.InvalidateUser(id);
                await _audit.LogAsync("User", id.ToString(), isActive ? "ACTIVATE" : "DEACTIVATE");
                return Ok(ApiResponse<UserDto>.SuccessResponse(user, $"{EntityName} status changed successfully"));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<UserDto>.ErrorResponse(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error occurred while changing status for user {id}");
                return StatusCode(500, ApiResponse<UserDto>.ErrorResponse("An error occurred while processing your request"));
            }
        }
    }
}
