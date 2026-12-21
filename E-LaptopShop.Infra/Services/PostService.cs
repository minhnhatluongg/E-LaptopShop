using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Entities;
using Ganss.Xss;
using Microsoft.EntityFrameworkCore;

namespace E_LaptopShop.Infra.Services
{
    public class PostService : IPostService
    {
        private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
        private static readonly Regex NonSlug = new(@"[^a-z0-9\- ]", RegexOptions.Compiled);
        private static readonly Regex MultiDash = new(@"-+", RegexOptions.Compiled);

        /// <summary>Làm sạch HTML từ trình soạn thảo: bỏ script, on*=, javascript:, iframe..., giữ định dạng cơ bản và ảnh http(s).</summary>
        private static readonly Lazy<HtmlSanitizer> Sanitizer = new(() =>
        {
            var s = new HtmlSanitizer();
            s.AllowedTags.Clear();
            foreach (var t in new[] { "p", "br", "hr", "h1", "h2", "h3", "h4", "strong", "b", "em", "i", "u", "s", "mark", "sub", "sup",
                                      "a", "ul", "ol", "li", "blockquote", "code", "pre", "img", "figure", "figcaption",
                                      "table", "thead", "tbody", "tr", "th", "td", "span", "div" })
                s.AllowedTags.Add(t);
            s.AllowedAttributes.Clear();
            foreach (var a in new[] { "href", "target", "rel", "src", "alt", "title", "width", "height", "colspan", "rowspan", "style", "class" })
                s.AllowedAttributes.Add(a);
            s.AllowedCssProperties.Clear();
            foreach (var c in new[] { "text-align", "color", "background-color", "width", "height", "max-width" })
                s.AllowedCssProperties.Add(c);
            s.AllowedSchemes.Clear();
            foreach (var sc in new[] { "http", "https", "mailto", "tel" })
                s.AllowedSchemes.Add(sc);
            s.PostProcessNode += (_, e) =>
            {
                // Link mở tab mới phải có rel=noopener để trang đích không điều khiển được tab của shop
                if (e.Node is AngleSharp.Dom.IElement el && el.TagName.Equals("A", StringComparison.OrdinalIgnoreCase)
                    && el.GetAttribute("target") == "_blank")
                    el.SetAttribute("rel", "noopener noreferrer");
            };
            return s;
        });

        private readonly ApplicationDbContext _db;
        private readonly IPermissionService _permissions;
        private readonly IAuditLogger _audit;

        public PostService(ApplicationDbContext db, IPermissionService permissions, IAuditLogger audit)
        {
            _db = db;
            _permissions = permissions;
            _audit = audit;
        }

        public static string SanitizeHtml(string? html) =>
            string.IsNullOrWhiteSpace(html) ? "" : Sanitizer.Value.Sanitize(html);

        private static string PlainText(string? html) =>
            Spaces.Replace(WebUtility.HtmlDecode(Tags.Replace(html ?? "", " ")), " ").Trim();

        /// <summary>~200 từ/phút.</summary>
        private static int ReadingMinutes(string plain) =>
            Math.Max(1, (int)Math.Round(plain.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 200.0));

        public static string ToSlug(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "bai-viet";
            text = text.Replace('đ', 'd').Replace('Đ', 'D');
            var normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (var ch in normalized)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            var s = NonSlug.Replace(sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant(), "").Replace(' ', '-');
            s = MultiDash.Replace(s, "-").Trim('-');
            if (s.Length > 200) s = s[..200].Trim('-');
            return string.IsNullOrEmpty(s) ? "bai-viet" : s;
        }

        private async Task<string> UniqueSlugAsync(string baseSlug, int? excludeId, CancellationToken ct)
        {
            var candidate = baseSlug;
            for (var i = 2; await _db.Posts.AnyAsync(p => p.Slug == candidate && p.Id != (excludeId ?? 0), ct); i++)
                candidate = $"{baseSlug}-{i}";
            return candidate;
        }

        private static IQueryable<PostListItemDto> Project(IQueryable<Post> q) => q.Select(p => new PostListItemDto
        {
            Id = p.Id,
            Title = p.Title,
            Slug = p.Slug,
            Excerpt = p.Excerpt,
            CoverImageUrl = p.CoverImageUrl,
            Category = p.Category,
            IsFeatured = p.IsFeatured,
            Status = p.Status,
            AuthorUserId = p.AuthorUserId,
            AuthorName = p.Author != null ? (p.Author.FirstName + " " + p.Author.LastName).Trim() : null,
            AuthorAvatarUrl = p.Author != null ? p.Author.AvatarUrl : null,
            PublishedAt = p.PublishedAt,
            ViewCount = p.ViewCount,
            // Ước lượng nhanh trong SQL: ~1200 ký tự HTML ≈ 1 phút đọc (trang chi tiết tính chính xác theo số từ)
            ReadingMinutes = p.Content == null ? 1 : (p.Content.Length / 1200 < 1 ? 1 : p.Content.Length / 1200),
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt
        });

        private static IQueryable<Post> ApplyFilters(IQueryable<Post> q, PostQuery query)
        {
            if (!string.IsNullOrWhiteSpace(query.Category)) q = q.Where(p => p.Category == query.Category);
            if (query.Featured.HasValue) q = q.Where(p => p.IsFeatured == query.Featured);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var s = query.Search.Trim();
                q = q.Where(p => p.Title.Contains(s) || (p.Excerpt != null && p.Excerpt.Contains(s)));
            }
            return q;
        }

        private IQueryable<Post> PublishedQuery()
        {
            var now = DateTime.UtcNow;
            return _db.Posts.AsNoTracking().Where(p => p.Status == PostStatuses.Published && p.PublishedAt != null && p.PublishedAt <= now);
        }

        // ═══════════════════════════════ Công khai ═══════════════════════════════

        public async Task<PagedResult<PostListItemDto>> GetPublishedAsync(PostQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(query.Page, 1);
            var pageSize = query.PageSize is < 1 or > 50 ? 12 : query.PageSize;
            var q = ApplyFilters(PublishedQuery(), query);
            var total = await q.CountAsync(ct);
            var items = await Project(q.OrderByDescending(p => p.PublishedAt).ThenByDescending(p => p.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);
            return new PagedResult<PostListItemDto>(items, page, pageSize, total);
        }

        public Task<List<PostCategoryCountDto>> GetCategoriesAsync(CancellationToken ct = default) =>
            PublishedQuery().Where(p => p.Category != null)
                .GroupBy(p => p.Category!)
                .Select(g => new PostCategoryCountDto { Category = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToListAsync(ct);

        public async Task<PostDetailDto> GetPublishedBySlugAsync(string slug, CancellationToken ct = default)
        {
            var post = await PublishedQuery().Where(p => p.Slug == slug).FirstOrDefaultAsync(ct)
                       ?? throw new NotFoundException("Không tìm thấy bài viết.");

            await _db.Posts.Where(p => p.Id == post.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ViewCount, p => p.ViewCount + 1), ct);

            var dto = await ToDetailAsync(post.Id, ct);
            dto.ViewCount += 1;

            var related = await Project(PublishedQuery()
                    .Where(p => p.Id != post.Id && p.Category == post.Category)
                    .OrderByDescending(p => p.PublishedAt).Take(3)).ToListAsync(ct);
            if (related.Count < 3)
            {
                var ids = related.Select(r => r.Id).Append(post.Id).ToList();
                related.AddRange(await Project(PublishedQuery().Where(p => !ids.Contains(p.Id))
                    .OrderByDescending(p => p.PublishedAt).Take(3 - related.Count)).ToListAsync(ct));
            }
            dto.Related = related;
            return dto;
        }

        private async Task<PostDetailDto> ToDetailAsync(int id, CancellationToken ct)
        {
            var head = await Project(_db.Posts.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct)
                       ?? throw new NotFoundException("Không tìm thấy bài viết.");
            var content = await _db.Posts.AsNoTracking().Where(p => p.Id == id).Select(p => p.Content).FirstAsync(ct);
            var dto = new PostDetailDto { Content = content };
            foreach (var prop in typeof(PostListItemDto).GetProperties())
                prop.SetValue(dto, prop.GetValue(head));
            dto.ReadingMinutes = ReadingMinutes(PlainText(content));
            return dto;
        }

        // ═══════════════════════════════ Quản trị ═══════════════════════════════

        private async Task<(bool CanManage, bool CanPublish)> RightsAsync(int userId, CancellationToken ct)
        {
            var perms = await _permissions.GetUserPermissionsAsync(userId, ct);
            return (perms.Contains(Permissions.PostsManage), perms.Contains(Permissions.PostsPublish));
        }

        public async Task<PagedResult<PostListItemDto>> GetAdminListAsync(int actorUserId, PostQuery query, CancellationToken ct = default)
        {
            var page = Math.Max(query.Page, 1);
            var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;
            var q = ApplyFilters(_db.Posts.AsNoTracking(), query);
            if (!string.IsNullOrWhiteSpace(query.Status) && !query.Status.Equals("all", StringComparison.OrdinalIgnoreCase))
                q = q.Where(p => p.Status == query.Status.ToUpper());
            if (query.Mine) q = q.Where(p => p.AuthorUserId == actorUserId);

            var total = await q.CountAsync(ct);
            var items = await Project(q.OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                .Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);
            return new PagedResult<PostListItemDto>(items, page, pageSize, total);
        }

        public Task<PostDetailDto> GetAdminAsync(int actorUserId, int id, CancellationToken ct = default) => ToDetailAsync(id, ct);

        private async Task ApplyAsync(Post post, UpsertPostRequest r, CancellationToken ct)
        {
            var title = (r.Title ?? "").Trim();
            if (title.Length is < 5 or > 200) throw new ValidationException("Tiêu đề từ 5 đến 200 ký tự.");

            var content = SanitizeHtml(r.Content);
            if (content.Length > 500_000) throw new ValidationException("Nội dung quá dài (tối đa ~500 KB HTML).");

            var excerpt = string.IsNullOrWhiteSpace(r.Excerpt) ? null : r.Excerpt.Trim();
            if (excerpt == null)
            {
                var plain = PlainText(content);
                excerpt = plain.Length <= 200 ? plain : plain[..200].TrimEnd() + "…";
                if (excerpt.Length == 0) excerpt = null;
            }
            if (excerpt is { Length: > 500 }) throw new ValidationException("Mô tả ngắn tối đa 500 ký tự.");

            var cover = string.IsNullOrWhiteSpace(r.CoverImageUrl) ? null : r.CoverImageUrl.Trim();
            if (cover != null && (cover.Length > 500 ||
                !(cover.StartsWith("https://") || cover.StartsWith("http://") || cover.StartsWith("/"))))
                throw new ValidationException("Ảnh bìa phải là đường dẫn http(s) hoặc ảnh đã tải lên.");

            var category = string.IsNullOrWhiteSpace(r.Category) ? null : r.Category.Trim();
            if (category is { Length: > 50 }) throw new ValidationException("Chuyên mục tối đa 50 ký tự.");

            var slugBase = ToSlug(string.IsNullOrWhiteSpace(r.Slug) ? title : r.Slug);
            post.Slug = await UniqueSlugAsync(slugBase, post.Id == 0 ? null : post.Id, ct);
            post.Title = title;
            post.Content = content;
            post.Excerpt = excerpt;
            post.CoverImageUrl = cover;
            post.Category = category;
            post.IsFeatured = r.IsFeatured;
        }

        public async Task<PostDetailDto> CreateAsync(int actorUserId, UpsertPostRequest request, CancellationToken ct = default)
        {
            var post = new Post { AuthorUserId = actorUserId, Status = PostStatuses.Draft, CreatedAt = DateTime.UtcNow };
            await ApplyAsync(post, request, ct);
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);
            _audit.Add("Post", post.Id.ToString(), "CREATE", newValues: new { post.Title, post.Slug }, userId: actorUserId);
            await _db.SaveChangesAsync(ct);
            return await ToDetailAsync(post.Id, ct);
        }

        private async Task<Post> LoadAsync(int id, CancellationToken ct) =>
            await _db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Không tìm thấy bài viết.");

        public async Task<PostDetailDto> UpdateAsync(int actorUserId, int id, UpsertPostRequest request, CancellationToken ct = default)
        {
            var post = await LoadAsync(id, ct);
            var (_, canPublish) = await RightsAsync(actorUserId, ct);
            if (!canPublish)
            {
                if (post.AuthorUserId != actorUserId)
                    throw new ForbiddenException("Bạn chỉ sửa được bài của mình. Sửa bài của người khác cần quyền \"Duyệt & đăng bài\".");
                if (post.Status == PostStatuses.Published)
                    throw new ForbiddenException("Bài đã đăng; cần quyền \"Duyệt & đăng bài\" để sửa nội dung đang hiển thị.");
            }

            await ApplyAsync(post, request, ct);
            post.UpdatedAt = DateTime.UtcNow;
            _audit.Add("Post", id.ToString(), "UPDATE", newValues: new { post.Title, post.Slug, post.Status }, userId: actorUserId);
            await _db.SaveChangesAsync(ct);
            return await ToDetailAsync(id, ct);
        }

        public async Task<PostDetailDto> ChangeStatusAsync(int actorUserId, int id, ChangePostStatusRequest request, CancellationToken ct = default)
        {
            var target = (request.Status ?? "").Trim().ToUpperInvariant();
            if (!PostStatuses.All.Contains(target)) throw new ValidationException("Trạng thái không hợp lệ.");

            var post = await LoadAsync(id, ct);
            var (_, canPublish) = await RightsAsync(actorUserId, ct);
            var isOwner = post.AuthorUserId == actorUserId;
            var from = post.Status;
            if (from == target)
            {
                // Bài đã đăng/hẹn giờ: người duyệt đổi giờ đăng, hoặc đăng ngay bài đang hẹn giờ
                if (target == PostStatuses.Published && canPublish)
                {
                    var now = DateTime.UtcNow;
                    var newAt = request.PublishAt ?? (post.PublishedAt > now ? now : post.PublishedAt);
                    if (newAt != post.PublishedAt)
                    {
                        var oldAt = post.PublishedAt;
                        post.PublishedAt = newAt;
                        post.UpdatedAt = now;
                        _audit.Add("Post", id.ToString(), "RESCHEDULE", new { publishedAt = oldAt }, new { publishedAt = newAt }, actorUserId);
                        await _db.SaveChangesAsync(ct);
                    }
                }
                return await ToDetailAsync(id, ct);
            }

            switch (target)
            {
                case PostStatuses.Pending:
                    if (!(isOwner || canPublish) || from is not (PostStatuses.Draft or PostStatuses.Hidden))
                        throw new ForbiddenException("Chỉ gửi duyệt được bài nháp của mình.");
                    EnsurePublishable(post);
                    break;
                case PostStatuses.Draft:
                    // Người viết rút bài đang chờ duyệt; người duyệt trả bài về nháp
                    if (!(canPublish || (isOwner && from == PostStatuses.Pending)))
                        throw new ForbiddenException("Bạn không thể chuyển bài này về nháp.");
                    break;
                case PostStatuses.Published:
                    if (!canPublish) throw new ForbiddenException("Cần quyền \"Duyệt & đăng bài\" để đăng bài.");
                    EnsurePublishable(post);
                    if (request.PublishAt.HasValue) post.PublishedAt = request.PublishAt.Value;
                    else if (post.PublishedAt == null || post.PublishedAt > DateTime.UtcNow) post.PublishedAt = DateTime.UtcNow;
                    break;
                case PostStatuses.Hidden:
                    if (!canPublish) throw new ForbiddenException("Cần quyền \"Duyệt & đăng bài\" để gỡ bài.");
                    break;
            }

            post.Status = target;
            post.UpdatedAt = DateTime.UtcNow;
            _audit.Add("Post", id.ToString(), target switch
            {
                PostStatuses.Published => "PUBLISH",
                PostStatuses.Hidden => "HIDE",
                PostStatuses.Pending => "SUBMIT",
                _ => "TO_DRAFT"
            }, new { status = from }, new { status = target, post.PublishedAt }, actorUserId);
            await _db.SaveChangesAsync(ct);
            return await ToDetailAsync(id, ct);
        }

        private static void EnsurePublishable(Post post)
        {
            if (PlainText(post.Content).Length < 100)
                throw new ValidationException("Nội dung quá ngắn để đăng (tối thiểu 100 ký tự).");
            if (string.IsNullOrWhiteSpace(post.CoverImageUrl))
                throw new ValidationException("Bài viết cần ảnh bìa trước khi đăng.");
        }

        public async Task DeleteAsync(int actorUserId, int id, CancellationToken ct = default)
        {
            var post = await LoadAsync(id, ct);
            var (_, canPublish) = await RightsAsync(actorUserId, ct);
            if (!canPublish && !(post.AuthorUserId == actorUserId && post.Status == PostStatuses.Draft))
                throw new ForbiddenException("Bạn chỉ xóa được bài nháp của mình.");

            _db.Posts.Remove(post);
            _audit.Add("Post", id.ToString(), "DELETE", new { post.Title, post.Status }, null, actorUserId);
            await _db.SaveChangesAsync(ct);
        }
    }
}
