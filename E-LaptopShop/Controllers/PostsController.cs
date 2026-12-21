using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Authorization;
using E_LaptopShop.Controllers.Api_version;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_LaptopShop.Controllers
{
    /// <summary>Blog: trang công khai (bài đã đăng) và quản trị (viết, duyệt, đăng, gỡ).</summary>
    [Route("api/v1/posts")]
    public class PostsController : ApiV1ControllerBase
    {
        private readonly IPostService _posts;

        public PostsController(IPostService posts) => _posts = posts;

        private int Me => User.GetUserIdOrZero();

        // ─────────────── Công khai ───────────────

        [HttpGet]
        [AllowAnonymous]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<PagedResult<PostListItemDto>>>> GetPublished([FromQuery] PostQuery query, CancellationToken ct)
        {
            query.Status = null;
            query.Mine = false;
            return Ok(ApiResponse<PagedResult<PostListItemDto>>.SuccessResponse(await _posts.GetPublishedAsync(query, ct)));
        }

        [HttpGet("categories")]
        [AllowAnonymous]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<List<PostCategoryCountDto>>>> GetCategories(CancellationToken ct)
            => Ok(ApiResponse<List<PostCategoryCountDto>>.SuccessResponse(await _posts.GetCategoriesAsync(ct)));

        [HttpGet("slug/{slug}")]
        [AllowAnonymous]
        [Tags(ApiTags.Public)]
        public async Task<ActionResult<ApiResponse<PostDetailDto>>> GetBySlug(string slug, CancellationToken ct)
            => Ok(ApiResponse<PostDetailDto>.SuccessResponse(await _posts.GetPublishedBySlugAsync(slug, ct)));

        // ─────────────── Quản trị ───────────────

        [HttpGet("admin")]
        [HasPermission(Permissions.PostsManage, Permissions.PostsPublish)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PagedResult<PostListItemDto>>>> AdminList([FromQuery] PostQuery query, CancellationToken ct)
            => Ok(ApiResponse<PagedResult<PostListItemDto>>.SuccessResponse(await _posts.GetAdminListAsync(Me, query, ct)));

        [HttpGet("admin/{id:int}")]
        [HasPermission(Permissions.PostsManage, Permissions.PostsPublish)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PostDetailDto>>> AdminGet(int id, CancellationToken ct)
            => Ok(ApiResponse<PostDetailDto>.SuccessResponse(await _posts.GetAdminAsync(Me, id, ct)));

        [HttpPost("admin")]
        [HasPermission(Permissions.PostsManage, Permissions.PostsPublish)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PostDetailDto>>> Create([FromBody] UpsertPostRequest request, CancellationToken ct)
            => Ok(ApiResponse<PostDetailDto>.SuccessResponse(await _posts.CreateAsync(Me, request, ct), "Đã lưu bản nháp."));

        [HttpPut("admin/{id:int}")]
        [HasPermission(Permissions.PostsManage, Permissions.PostsPublish)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PostDetailDto>>> Update(int id, [FromBody] UpsertPostRequest request, CancellationToken ct)
            => Ok(ApiResponse<PostDetailDto>.SuccessResponse(await _posts.UpdateAsync(Me, id, request, ct), "Đã lưu bài viết."));

        /// <summary>Đổi trạng thái: PENDING (gửi duyệt), PUBLISHED (đăng / hẹn giờ), HIDDEN (gỡ), DRAFT (về nháp).</summary>
        [HttpPost("admin/{id:int}/status")]
        [HasPermission(Permissions.PostsManage, Permissions.PostsPublish)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<PostDetailDto>>> ChangeStatus(int id, [FromBody] ChangePostStatusRequest request, CancellationToken ct)
            => Ok(ApiResponse<PostDetailDto>.SuccessResponse(await _posts.ChangeStatusAsync(Me, id, request, ct), "Đã cập nhật trạng thái bài viết."));

        [HttpDelete("admin/{id:int}")]
        [HasPermission(Permissions.PostsManage, Permissions.PostsPublish)]
        [Tags(ApiTags.Admin)]
        public async Task<ActionResult<ApiResponse<object>>> Delete(int id, CancellationToken ct)
        {
            await _posts.DeleteAsync(Me, id, ct);
            return Ok(ApiResponse<object>.SuccessResponse(null!, "Đã xóa bài viết."));
        }
    }
}
