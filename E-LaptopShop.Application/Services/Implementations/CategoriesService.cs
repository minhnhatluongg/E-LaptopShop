using AutoMapper;
using E_LaptopShop.Application.DTOs.QueryParams___forGetAll;
using E_LaptopShop.Application.Services.Base;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Services.Implementations
{
    public class CategoriesService : BaseService<Category, CategoryDto, CategoryCreateRequestDto, CategoryUpdateRequestDto, CategoriesParams>, ICategoryService
    {
        private readonly ICategoryRepository _categoryRepository;
        private readonly ISlugGenerator _slugGenerator;
        private readonly ICategoryGroupPolicy _groupPolicy;
        private readonly IAuditLogger _audit;
        /// <summary>Giá trị trước khi sửa (chụp trong ValidateUpdateDto, trước khi AutoMapper ghi đè) — dùng cho audit.</summary>
        private object? _updateSnapshot;

        public CategoriesService(
            IMapper mapper,
            ILogger<CategoriesService> logger,
            ISlugGenerator slugGenerator,
            ICategoryRepository categoryRepository,
            ICategoryGroupPolicy groupPolicy,
            IAuditLogger audit
            ) : base(mapper, logger)
        {
            _slugGenerator = slugGenerator;
            _categoryRepository = categoryRepository;
            _groupPolicy = groupPolicy;
            _audit = audit;
        }

        private static object Snapshot(Category c) =>
            new { c.Name, c.Slug, c.Description, c.ParentId, c.GroupId, c.IsActive, c.DisplayOrder };

        protected override IQueryable<Category> ApplyBusinessFilters(IQueryable<Category> q, CategoriesParams p)
        {
            if (p.Id is > 0) q = q.Where(x => x.Id == p.Id);
            if (p.ParentId is > 0) q = q.Where(x => x.ParentId == p.ParentId);
            if (p.GroupId is > 0) q = q.Where(x => x.GroupId == p.GroupId);

            if (!string.IsNullOrWhiteSpace(p.Name))
            {
                var s = p.Name.Trim();
                q = q.Where(x => EF.Functions.Like(x.Name, $"%{s}%"));
            }

            if (!string.IsNullOrWhiteSpace(p.Slug))
            {
                var s = p.Slug.Trim();
                q = q.Where(x => x.Slug == s);
            }

            if (!string.IsNullOrWhiteSpace(p.Description))
            {
                var s = p.Description.Trim();
                q = q.Where(x => x.Description != null && EF.Functions.Like(x.Description, $"%{s}%"));
            }

            if (p.IsActive.HasValue) q = q.Where(x => x.IsActive == p.IsActive.Value);

            if (p.CreatedFrom.HasValue) q = q.Where(x => x.CreatedAt >= p.CreatedFrom.Value);
            if (p.CreatedTo.HasValue) q = q.Where(x => x.CreatedAt < p.CreatedTo.Value);
            if (p.UpdatedFrom.HasValue) q = q.Where(x => x.UpdatedAt >= p.UpdatedFrom.Value);
            if (p.UpdatedTo.HasValue) q = q.Where(x => x.UpdatedAt < p.UpdatedTo.Value);

            return q;
        }

        protected override IQueryable<Category> ApplyDomainSearch(IQueryable<Category> q, CategoriesParams p)
        {
            if (string.IsNullOrWhiteSpace(p.Search)) return q;

            var s = p.Search.Trim();
            return q.Where(x =>
                EF.Functions.Like(x.Name, $"%{s}%") ||
                (x.Slug != null && EF.Functions.Like(x.Slug, $"%{s}%")) ||
                (x.Description != null && EF.Functions.Like(x.Description, $"%{s}%"))
            );
        }

        protected override IQueryable<Category> ApplyDomainSorting(IQueryable<Category> q, CategoriesParams p)
        {
            return ApplySortingByMap(q, p.SortBy, p.IsAscending);
        }

        protected override async Task ApplyCreateBusinessRules(Category entity, CategoryCreateRequestDto dto, CancellationToken ct)
        {
            await base.ApplyCreateBusinessRules(entity, dto, ct);
            if (string.IsNullOrWhiteSpace(entity.Name))
                throw new Common.Exceptions.ValidationException("Tên danh mục không được để trống.");

            // Nhóm: chọn rõ, hoặc theo cha, gốc thì laptop. Con khác nhóm cha → 422 (ICategoryGroupPolicy).
            var parentId = dto.ParentId is > 0 ? dto.ParentId : null;
            var placement = await _groupPolicy.ResolveAsync(new CategoryPlacementRequest
            {
                ParentId = parentId,
                ParentChanged = parentId != null,
                RequestedGroupId = dto.GroupId is > 0 ? dto.GroupId : null,
            }, ct);
            entity.ParentId = parentId;
            entity.GroupId = placement.GroupId;
            entity.DisplayOrder = dto.DisplayOrder is > 0 ? dto.DisplayOrder.Value : 0;
            await EnsureUniqueSiblingNameAsync(entity.ParentId, entity.Name, null, ct);

            entity.Slug = await _slugGenerator.GenerateSlugAsync(entity.Name, entitySet: "Category", excludeId: null, ct);
            entity.IsActive = true;
            entity.CreatedAt = DateTime.UtcNow;
        }

        protected override Task ValidateUpdateDto(int id, CategoryUpdateRequestDto dto, Category existing, CancellationToken ct)
        {
            _updateSnapshot = Snapshot(existing);
            return base.ValidateUpdateDto(id, dto, existing, ct);
        }

        protected override async Task ApplyUpdateBusinessRules(Category entity, CategoryUpdateRequestDto dto, CancellationToken ct)
        {
            await base.ApplyUpdateBusinessRules(entity, dto, ct);
            if (string.IsNullOrWhiteSpace(entity.Name))
                throw new Common.Exceptions.ValidationException("Tên danh mục không được để trống.");

            // ParentId: null = giữ, 0 = về gốc. GroupId: null = giữ. Kiểm tra cùng nhóm với cha + không tạo vòng.
            int? newParent = dto.ParentId switch { null => entity.ParentId, <= 0 => null, var p => p };
            var parentChanged = newParent != entity.ParentId;
            var placement = await _groupPolicy.ResolveAsync(new CategoryPlacementRequest
            {
                CategoryId = entity.Id,
                ParentId = newParent,
                ParentChanged = parentChanged,
                RequestedGroupId = dto.GroupId is > 0 ? dto.GroupId : null,
                CurrentGroupId = entity.GroupId,
            }, ct);
            entity.ParentId = newParent;
            entity.GroupId = placement.GroupId;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            if (dto.DisplayOrder.HasValue) entity.DisplayOrder = Math.Max(dto.DisplayOrder.Value, 0);
            // Đổi nhóm: con cháu + dòng bộ thuộc tính riêng đi theo (entity đang tracking, lưu cùng SaveChanges của Update)
            var cascaded = placement.GroupChanged && placement.GroupId is int newGroup
                ? await _groupPolicy.CascadeGroupAsync(entity.Id, newGroup, ct)
                : 0;
            await EnsureUniqueSiblingNameAsync(entity.ParentId, entity.Name, entity.Id, ct);

            // Chỉ đổi slug khi người dùng nhập slug mới (đổi slug làm hỏng link cũ)
            if (!string.IsNullOrWhiteSpace(dto.Slug) && dto.Slug.Trim() != entity.Slug)
                entity.Slug = await _slugGenerator.GenerateSlugAsync(dto.Slug.Trim(), entitySet: "Category", excludeId: entity.Id, ct);
            entity.UpdatedAt = DateTime.UtcNow;

            _audit.Add("Category", entity.Id.ToString(), "UPDATE", _updateSnapshot,
                new { category = Snapshot(entity), cascadedRecords = cascaded });
        }

        /// <summary>Trùng tên cùng cấp (UX_Categories_Parent_Name) → 409 thay vì lỗi SQL.</summary>
        private async Task EnsureUniqueSiblingNameAsync(int? parentId, string name, int? excludeId, CancellationToken ct)
        {
            var exists = await _categoryRepository.GetQueryable()
                .AnyAsync(c => c.ParentId == parentId && c.Name == name && (excludeId == null || c.Id != excludeId), ct);
            if (exists)
                throw new Common.Exceptions.ConflictException($"Đã có danh mục \"{name}\" cùng cấp.",
                    new { parentId, name }, "CATEGORY_NAME_EXISTS");
        }

        protected override async Task<Category> CreateEntityAsync(Category entity, CancellationToken ct)
        {
            var created = await _categoryRepository.AddAsync(entity, ct);
            try
            {
                await _audit.LogAsync("Category", created.Id.ToString(), "CREATE", null, Snapshot(created), ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Audit log failed for category {Id}", created.Id);
            }
            return created;
        }

        protected override async Task<bool> DeleteEntityAsync(int id, CancellationToken ct)
        {
            return await _categoryRepository.DeleteAsync(id, ct);
        }

        protected override IQueryable<Category> GetBaseQueryable(CategoriesParams queryParams)
        {
            return _categoryRepository.GetQueryable();
        }

        protected override Task<Category?> GetEntityByIdAsync(int id, CancellationToken ct)
        {
            return _categoryRepository.GetByIdAsync(id, ct);
        }

        protected override Task<Category> UpdateEntityAsync(Category entity, CancellationToken ct)
        {
            return _categoryRepository.UpdateAsync(entity, ct);
        }
    }
}
