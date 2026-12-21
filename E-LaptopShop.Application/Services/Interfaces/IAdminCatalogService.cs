using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>
    /// Ghi catalog đa nhóm cho trang quản trị: nhóm hàng, bộ thuộc tính theo nhóm/danh mục, thuộc tính + giá trị,
    /// thông số sản phẩm, biến thể (kèm dòng tồn kho), giá/khuyến mãi, nổi bật. Mọi thao tác ghi đều validate,
    /// chạy trong transaction và ghi AuditLogs (xem docs/09_MULTI_GROUP_CATALOG_DESIGN.md).
    /// </summary>
    public interface IAdminCatalogService
    {
        // ── Nhóm hàng ──
        Task<List<AdminProductGroupDto>> GetGroupsAsync(CancellationToken ct = default);
        Task<AdminProductGroupDto> GetGroupAsync(int id, CancellationToken ct = default);
        Task<AdminProductGroupDto> CreateGroupAsync(int actorUserId, CreateProductGroupRequest request, CancellationToken ct = default);
        Task<AdminProductGroupDto> UpdateGroupAsync(int actorUserId, int id, UpdateProductGroupRequest request, CancellationToken ct = default);
        Task<AdminProductGroupDto> SetGroupActiveAsync(int actorUserId, int id, bool isActive, CancellationToken ct = default);
        /// <summary>Chỉ xóa được khi không còn danh mục nào (kể cả đã xóa mềm) trỏ tới nhóm; nhóm laptop không xóa được.</summary>
        Task DeleteGroupAsync(int actorUserId, int id, CancellationToken ct = default);

        // ── Bộ thuộc tính ──
        Task<AttributeSetDto> GetAttributeSetAsync(int groupId, int? categoryId, CancellationToken ct = default);
        /// <summary>Thay toàn bộ dòng của phạm vi (nhóm, danh mục?) trong một transaction.</summary>
        Task<AttributeSetDto> ReplaceAttributeSetAsync(int actorUserId, int groupId, int? categoryId, ReplaceAttributeSetRequest request, CancellationToken ct = default);

        // ── Thông số sản phẩm ──
        Task<AdminProductSpecsDto> GetProductSpecsAsync(int productId, CancellationToken ct = default);
        /// <summary>Thay toàn bộ ProductSpecValues của sản phẩm. draft = true: bỏ qua kiểm tra thuộc tính bắt buộc.</summary>
        Task<AdminProductSpecsDto> ReplaceProductSpecsAsync(int actorUserId, int productId, IReadOnlyList<ProductSpecInput> items, bool draft, CancellationToken ct = default);

        // ── Giá / khuyến mãi / nổi bật ──
        Task<ProductPricingDto> GetPricingAsync(int productId, CancellationToken ct = default);
        Task<ProductPricingDto> UpdatePricingAsync(int actorUserId, int productId, UpdateProductPricingRequest request, CancellationToken ct = default);
        Task<ProductFeaturedDto> SetFeaturedAsync(int actorUserId, int productId, bool isFeatured, CancellationToken ct = default);

        // ── Thuộc tính + giá trị ──
        Task<List<ProductAttributeDto>> GetAttributesAsync(bool includeInactive, CancellationToken ct = default);
        Task<ProductAttributeDto> CreateAttributeAsync(int actorUserId, CreateAttributeDto dto, CancellationToken ct = default);
        Task<ProductAttributeDto> UpdateAttributeAsync(int actorUserId, int attributeId, UpdateAttributeDto dto, CancellationToken ct = default);
        /// <summary>Xóa thuộc tính chưa được dùng (bộ thuộc tính, thông số, biến thể) → 409 nếu đang dùng. Trả false nếu không tồn tại.</summary>
        Task<bool> DeleteAttributeAsync(int actorUserId, int attributeId, CancellationToken ct = default);
        Task<ProductAttributeValueDto> AddAttributeValueAsync(int actorUserId, int attributeId, CreateAttributeValueDto dto, CancellationToken ct = default);
        Task<ProductAttributeValueDto> UpdateAttributeValueAsync(int actorUserId, int valueId, UpdateAttributeValueDto dto, CancellationToken ct = default);
        /// <summary>Giá trị đang được thông số/biến thể dùng → 409. Trả false nếu không tồn tại.</summary>
        Task<bool> DeleteAttributeValueAsync(int actorUserId, int valueId, CancellationToken ct = default);

        // ── Biến thể ──
        /// <summary>includeInternal = false (khách): chỉ biến thể đang bán, không có giá vốn.</summary>
        Task<List<ProductVariantDto>> GetVariantsAsync(int productId, bool includeInternal, CancellationToken ct = default);
        Task<List<ProductVariantDto>> CreateVariantsAsync(int actorUserId, int productId, IReadOnlyList<CreateVariantDto> variants, bool clearExisting, CancellationToken ct = default);
        /// <summary>Trả null nếu không tìm thấy biến thể.</summary>
        Task<ProductVariantDto?> UpdateVariantAsync(int actorUserId, int variantId, UpdateVariantDto dto, CancellationToken ct = default);
        /// <summary>Xóa hẳn nếu chưa từng phát sinh giao dịch; ngược lại chuyển ngừng bán. Trả null nếu không tìm thấy.</summary>
        Task<VariantDeleteResultDto?> DeleteVariantAsync(int actorUserId, int variantId, CancellationToken ct = default);
    }

    /// <summary>Yêu cầu xếp chỗ một danh mục (tạo/sửa): cha mới và nhóm yêu cầu.</summary>
    public sealed class CategoryPlacementRequest
    {
        /// <summary>Null khi tạo mới.</summary>
        public int? CategoryId { get; init; }
        /// <summary>Cha sau khi lưu (null = gốc).</summary>
        public int? ParentId { get; init; }
        public bool ParentChanged { get; init; }
        /// <summary>Nhóm admin chọn (null = không đổi khi sửa / theo cha hoặc laptop khi tạo).</summary>
        public int? RequestedGroupId { get; init; }
        /// <summary>GroupId đang lưu của danh mục (khi sửa).</summary>
        public int? CurrentGroupId { get; init; }
    }

    public sealed class CategoryPlacementResult
    {
        /// <summary>GroupId cần lưu cho danh mục.</summary>
        public int? GroupId { get; init; }
        /// <summary>Nhóm hiệu lực trước khi sửa (null khi tạo mới).</summary>
        public int? PreviousEffectiveGroupId { get; init; }
        public bool GroupChanged { get; init; }
    }

    /// <summary>
    /// Quy tắc nhóm của danh mục (dùng bởi CategoriesService): nhóm phải tồn tại, danh mục con cùng nhóm với cha (422),
    /// không tạo vòng cha–con (422). Khi đổi nhóm: danh mục con và dòng bộ thuộc tính riêng của chúng đi theo
    /// (chỉ sửa entity đang tracking — được lưu cùng SaveChanges của thao tác chính).
    /// </summary>
    public interface ICategoryGroupPolicy
    {
        Task<CategoryPlacementResult> ResolveAsync(CategoryPlacementRequest request, CancellationToken ct = default);

        /// <summary>Đưa con cháu có GroupId riêng và dòng CategoryAttributes riêng của cây danh mục sang nhóm mới. Trả số bản ghi bị đổi.</summary>
        Task<int> CascadeGroupAsync(int categoryId, int groupId, CancellationToken ct = default);
    }
}
