using AutoMapper;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.Categories.Commands.CreateCategory;
using E_LaptopShop.Application.Features.Categories.Commands.UpdateCategory;

namespace E_LaptopShop.Application.Mappings;

public class CategoryMappingProfile : Profile
{
    public CategoryMappingProfile()
    {
        CreateMap<Category, CategoryDto>();
        CreateMap<CreateCategoryCommand, Category>();
        CreateMap<UpdateCategoryCommand, Category>();

        // CategoriesService (BaseService) map từ RequestDto: thiếu hai map này thì tạo/sửa danh mục lỗi 500.
        // Slug do service sinh (tạo mới) hoặc chỉ đổi khi người dùng gửi slug khác rỗng (sửa).
        // ParentId/GroupId/IsActive/DisplayOrder do CategoriesService xử lý (null = giữ nguyên khi sửa, kiểm tra nhóm cha–con).
        CreateMap<CategoryCreateRequestDto, Category>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.Slug, o => o.Ignore())
            .ForMember(d => d.ParentId, o => o.Ignore())
            .ForMember(d => d.GroupId, o => o.Ignore())
            .ForMember(d => d.DisplayOrder, o => o.Ignore())
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Name.Trim()))
            .ForMember(d => d.Description, o => o.MapFrom(s => string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim()));
        CreateMap<CategoryUpdateRequestDto, Category>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.Slug, o => o.Ignore())
            .ForMember(d => d.ParentId, o => o.Ignore())
            .ForMember(d => d.GroupId, o => o.Ignore())
            .ForMember(d => d.IsActive, o => o.Ignore())
            .ForMember(d => d.DisplayOrder, o => o.Ignore())
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Name.Trim()))
            .ForMember(d => d.Description, o => o.MapFrom(s => string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim()));
    }
} 