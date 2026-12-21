using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// Blog. Quyền: posts.manage = viết, sửa bài của mình khi chưa đăng, gửi duyệt;
    /// posts.publish = duyệt/đăng/gỡ, sửa và xóa mọi bài.
    /// </summary>
    public interface IPostService
    {
        // Công khai
        Task<PagedResult<PostListItemDto>> GetPublishedAsync(PostQuery query, CancellationToken ct = default);
        Task<List<PostCategoryCountDto>> GetCategoriesAsync(CancellationToken ct = default);
        /// <summary>Bài đã đăng theo slug; tăng lượt xem.</summary>
        Task<PostDetailDto> GetPublishedBySlugAsync(string slug, CancellationToken ct = default);

        // Quản trị
        Task<PagedResult<PostListItemDto>> GetAdminListAsync(int actorUserId, PostQuery query, CancellationToken ct = default);
        Task<PostDetailDto> GetAdminAsync(int actorUserId, int id, CancellationToken ct = default);
        Task<PostDetailDto> CreateAsync(int actorUserId, UpsertPostRequest request, CancellationToken ct = default);
        Task<PostDetailDto> UpdateAsync(int actorUserId, int id, UpsertPostRequest request, CancellationToken ct = default);
        Task<PostDetailDto> ChangeStatusAsync(int actorUserId, int id, ChangePostStatusRequest request, CancellationToken ct = default);
        Task DeleteAsync(int actorUserId, int id, CancellationToken ct = default);
    }
}
