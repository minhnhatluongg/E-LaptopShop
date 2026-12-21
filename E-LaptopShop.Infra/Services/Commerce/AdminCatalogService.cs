using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using E_LaptopShop.Application.Common.Catalog;
using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Constants;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Infra.Services.Commerce
{
    /// <summary>
    /// Ghi catalog đa nhóm cho trang quản trị (xem docs/09_MULTI_GROUP_CATALOG_DESIGN.md).
    /// Quy ước giữ dữ liệu khớp với CatalogService:
    /// - Sản phẩm có biến thể đang bán: ProductVariants.Price là giá bán cuối; Products.Price/Discount chỉ là bản sao
    ///   (giá niêm yết + % làm tròn 2 chữ số) của biến thể đại diện (mặc định / duy nhất / rẻ nhất), cập nhật cùng transaction.
    /// - Một sản phẩm có biến thể đang bán luôn có đúng một biến thể mặc định đang bán (tự chọn biến thể đầu tiên theo DisplayOrder nếu thiếu).
    /// - Tồn biến thể nằm ở dòng Inventories (VariantId); mọi thay đổi đi qua StockLedger (có lịch sử kho).
    /// </summary>
    public sealed class AdminCatalogService : IAdminCatalogService
    {
        private const int MaxBindings = 200;
        private const int MaxSpecItems = 200;
        private const int MaxVariantsPerRequest = 200;

        private const string AuditGroup = "ProductGroup";
        private const string AuditBindings = "CategoryAttributes";
        private const string AuditProduct = "Product";
        private const string AuditAttribute = "ProductAttribute";
        private const string AuditAttributeValue = "ProductAttributeValue";
        private const string AuditVariant = "ProductVariant";
        private const string PriceChangedEvent = "PRICE_CHANGED";

        private static readonly Regex CodeRegex = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IAuditLogger _audit;
        private readonly IPermissionService _permissions;
        private readonly ILogger<AdminCatalogService> _logger;

        public AdminCatalogService(ApplicationDbContext db, IAuditLogger audit, IPermissionService permissions, ILogger<AdminCatalogService> logger)
        {
            _db = db;
            _audit = audit;
            _permissions = permissions;
            _logger = logger;
        }

        // ═══════════════════════════════════════════════════════════════ Nhóm hàng

        private static IQueryable<AdminProductGroupDto> ProjectGroups(IQueryable<ProductGroup> q) =>
            q.Select(g => new AdminProductGroupDto
            {
                Id = g.Id,
                Code = g.Code,
                Name = g.Name,
                Description = g.Description,
                Icon = g.Icon,
                DisplayOrder = g.DisplayOrder,
                IsActive = g.IsActive,
                IsSystem = g.Code == ProductGroupCodes.Laptop,
                CreatedAt = g.CreatedAt,
                UpdatedAt = g.UpdatedAt,
                CategoryCount = g.Categories.Count(c => !c.IsDeleted),
                AttributeCount = g.CategoryAttributes.Count(),
            });

        public async Task<List<AdminProductGroupDto>> GetGroupsAsync(CancellationToken ct = default) =>
            await ProjectGroups(_db.ProductGroups.AsNoTracking())
                .OrderBy(g => g.DisplayOrder).ThenBy(g => g.Id)
                .ToListAsync(ct);

        public async Task<AdminProductGroupDto> GetGroupAsync(int id, CancellationToken ct = default) =>
            await ProjectGroups(_db.ProductGroups.AsNoTracking().Where(g => g.Id == id)).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Không tìm thấy nhóm hàng #{id}.", new { groupId = id }, "GROUP_NOT_FOUND");

        private static (string Name, string? Description, string? Icon) ValidateGroupFields(string? name, string? description, string? icon)
        {
            var errors = new Dictionary<string, List<string>>();
            var n = (name ?? "").Trim();
            if (n.Length == 0) AddError(errors, "name", "Tên nhóm là bắt buộc.");
            else if (n.Length > 100) AddError(errors, "name", "Tên nhóm tối đa 100 ký tự.");
            var d = Clean(description);
            if (d is { Length: > 500 }) AddError(errors, "description", "Mô tả tối đa 500 ký tự.");
            var i = Clean(icon)?.ToLowerInvariant();
            if (i != null && (i.Length > 50 || !CodeRegex.IsMatch(i)))
                AddError(errors, "icon", "Icon chỉ gồm chữ thường a-z, số và gạch ngang (tối đa 50 ký tự), ví dụ \"pc-case\".");
            ThrowIfErrors(errors, "Thông tin nhóm hàng không hợp lệ.", "INVALID_GROUP");
            return (n, d, i);
        }

        private static object GroupSnapshot(ProductGroup g) =>
            new { g.Code, g.Name, g.Description, g.Icon, g.DisplayOrder, g.IsActive };

        public async Task<AdminProductGroupDto> CreateGroupAsync(int actorUserId, CreateProductGroupRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ValidationException("Thiếu dữ liệu nhóm hàng.", code: "INVALID_GROUP");
            var code = (request.Code ?? "").Trim();
            if (code.Length == 0 || code.Length > 50 || !CodeRegex.IsMatch(code))
                throw new ValidationException("Mã nhóm chỉ gồm chữ thường a-z, số và gạch ngang, không bắt đầu/kết thúc bằng gạch ngang (tối đa 50 ký tự), ví dụ \"tai-nghe\".",
                    new { code }, code: "INVALID_GROUP_CODE");
            if (code == ProductGroupCodes.All)
                throw new ValidationException($"Mã \"{ProductGroupCodes.All}\" được dành riêng cho bộ lọc.", new { code }, code: "INVALID_GROUP_CODE");
            var (name, description, icon) = ValidateGroupFields(request.Name, request.Description, request.Icon);
            if (request.DisplayOrder is < 0)
                throw new ValidationException("Thứ tự hiển thị không được âm.", code: "INVALID_GROUP");

            if (await _db.ProductGroups.AsNoTracking().AnyAsync(g => g.Code == code, ct))
                throw new ConflictException($"Mã nhóm \"{code}\" đã tồn tại.", new { code }, "GROUP_CODE_EXISTS");

            var displayOrder = request.DisplayOrder
                               ?? (await _db.ProductGroups.AsNoTracking().MaxAsync(g => (int?)g.DisplayOrder, ct) ?? 0) + 1;

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var group = new ProductGroup
            {
                Code = code,
                Name = name,
                Description = description,
                Icon = icon,
                DisplayOrder = displayOrder,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            };
            _db.ProductGroups.Add(group);
            await SaveAsync(ct);
            // IsActive có default DB = 1: chèn false sẽ bị bỏ qua → cập nhật sau khi chèn
            if (!request.IsActive) group.IsActive = false;
            _audit.Add(AuditGroup, group.Id.ToString(), "CREATE", null, GroupSnapshot(group), Actor(actorUserId));
            await SaveAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Product group {Code} (#{Id}) created by user {User}", code, group.Id, actorUserId);
            return await GetGroupAsync(group.Id, ct);
        }

        public async Task<AdminProductGroupDto> UpdateGroupAsync(int actorUserId, int id, UpdateProductGroupRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ValidationException("Thiếu dữ liệu nhóm hàng.", code: "INVALID_GROUP");
            var group = await _db.ProductGroups.FirstOrDefaultAsync(g => g.Id == id, ct)
                        ?? throw new NotFoundException($"Không tìm thấy nhóm hàng #{id}.", new { groupId = id }, "GROUP_NOT_FOUND");
            if (request.Code != null && !string.Equals(request.Code.Trim(), group.Code, StringComparison.Ordinal))
                throw new ValidationException("Mã nhóm không đổi được sau khi tạo (đang dùng trong URL, bộ lọc và script).",
                    new { current = group.Code, requested = request.Code }, code: "GROUP_CODE_IMMUTABLE");
            var (name, description, icon) = ValidateGroupFields(request.Name, request.Description, request.Icon);
            if (request.DisplayOrder is < 0)
                throw new ValidationException("Thứ tự hiển thị không được âm.", code: "INVALID_GROUP");
            if (request.IsActive == false && group.Code == ProductGroupCodes.Laptop)
                throw new BusinessRuleException("SystemGroup", "Không thể ngừng hoạt động nhóm laptop (nhóm mặc định).",
                    new { groupId = id }, "SYSTEM_GROUP");

            var old = GroupSnapshot(group);
            group.Name = name;
            group.Description = description;
            group.Icon = icon;
            if (request.DisplayOrder.HasValue) group.DisplayOrder = request.DisplayOrder.Value;
            if (request.IsActive.HasValue) group.IsActive = request.IsActive.Value;
            group.UpdatedAt = DateTime.UtcNow;
            _audit.Add(AuditGroup, id.ToString(), "UPDATE", old, GroupSnapshot(group), Actor(actorUserId));
            await SaveAsync(ct);
            return await GetGroupAsync(id, ct);
        }

        public async Task<AdminProductGroupDto> SetGroupActiveAsync(int actorUserId, int id, bool isActive, CancellationToken ct = default)
        {
            var group = await _db.ProductGroups.FirstOrDefaultAsync(g => g.Id == id, ct)
                        ?? throw new NotFoundException($"Không tìm thấy nhóm hàng #{id}.", new { groupId = id }, "GROUP_NOT_FOUND");
            if (!isActive && group.Code == ProductGroupCodes.Laptop)
                throw new BusinessRuleException("SystemGroup", "Không thể ngừng hoạt động nhóm laptop (nhóm mặc định).",
                    new { groupId = id }, "SYSTEM_GROUP");
            if (group.IsActive != isActive)
            {
                group.IsActive = isActive;
                group.UpdatedAt = DateTime.UtcNow;
                _audit.Add(AuditGroup, id.ToString(), isActive ? "ACTIVATE" : "DEACTIVATE",
                    new { isActive = !isActive }, new { isActive }, Actor(actorUserId));
                await SaveAsync(ct);
            }
            return await GetGroupAsync(id, ct);
        }

        public async Task DeleteGroupAsync(int actorUserId, int id, CancellationToken ct = default)
        {
            var group = await _db.ProductGroups.FirstOrDefaultAsync(g => g.Id == id, ct)
                        ?? throw new NotFoundException($"Không tìm thấy nhóm hàng #{id}.", new { groupId = id }, "GROUP_NOT_FOUND");
            if (group.Code == ProductGroupCodes.Laptop)
                throw new BusinessRuleException("SystemGroup", "Không thể xóa nhóm laptop (nhóm mặc định).", new { groupId = id }, "SYSTEM_GROUP");
            // Kể cả danh mục đã xóa mềm: FK vẫn trỏ tới nhóm
            var categoryCount = await _db.Categories.IgnoreQueryFilters().AsNoTracking().CountAsync(c => c.GroupId == id, ct);
            if (categoryCount > 0)
                throw new ConflictException($"Nhóm đang có {categoryCount} danh mục — chuyển danh mục sang nhóm khác hoặc ngừng hoạt động nhóm thay vì xóa.",
                    new { groupId = id, categoryCount }, "GROUP_IN_USE");

            _audit.Add(AuditGroup, id.ToString(), "DELETE", GroupSnapshot(group), null, Actor(actorUserId));
            _db.ProductGroups.Remove(group); // CategoryAttributes của nhóm xóa theo (FK cascade)
            await SaveAsync(ct);
            _logger.LogInformation("Product group {Code} (#{Id}) deleted by user {User}", group.Code, id, actorUserId);
        }

        // ═══════════════════════════════════════════════════════════════ Bộ thuộc tính

        private IQueryable<CategoryAttribute> ScopeQuery(int groupId, int? categoryId) =>
            categoryId is int cid
                ? _db.CategoryAttributes.Where(b => b.GroupId == groupId && b.CategoryId == cid)
                : _db.CategoryAttributes.Where(b => b.GroupId == groupId && b.CategoryId == null);

        private static CategoryAttributeBindingDto ToBindingDto(CategoryAttribute b) => new()
        {
            Id = b.Id,
            GroupId = b.GroupId,
            CategoryId = b.CategoryId,
            AttributeId = b.AttributeId,
            AttributeCode = b.Attribute?.Slug ?? "",
            AttributeName = b.Attribute?.Name ?? "",
            DataType = b.Attribute?.DataType ?? "",
            Unit = b.Attribute?.Unit,
            Section = b.Section,
            DisplayOrder = b.DisplayOrder,
            IsRequired = b.IsRequired,
            IsFilterable = b.IsFilterable,
            IsComparable = b.IsComparable,
            ShowOnCard = b.ShowOnCard,
            IsVariantOption = b.IsVariantOption,
            DisplayTemplate = b.DisplayTemplate,
        };

        /// <summary>Bộ thuộc tính hiệu lực (giống CatalogService.BindingsFor): dòng gần danh mục nhất thắng.</summary>
        private async Task<List<CategoryAttribute>> EffectiveBindingsAsync(int groupId, int? categoryId,
            IReadOnlyDictionary<int, CatalogTree.CatRow> cats, CancellationToken ct)
        {
            var ancestry = CatalogTree.Ancestry(cats, categoryId);
            var rows = await _db.CategoryAttributes.AsNoTracking().Include(b => b.Attribute)
                .Where(b => b.GroupId == groupId && (b.CategoryId == null || ancestry.Contains(b.CategoryId.Value)))
                .ToListAsync(ct);
            return rows
                .GroupBy(b => b.AttributeId)
                .Select(g => g.OrderByDescending(b => b.CategoryId == null ? -1 : ancestry.IndexOf(b.CategoryId.Value)).First())
                .OrderBy(b => b.DisplayOrder).ThenBy(b => b.AttributeId)
                .ToList();
        }

        private async Task<(ProductGroup Group, string? CategoryName, Dictionary<int, CatalogTree.CatRow> Cats)> ValidateScopeAsync(
            int groupId, int? categoryId, CancellationToken ct)
        {
            var group = await _db.ProductGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId, ct)
                        ?? throw new NotFoundException($"Không tìm thấy nhóm hàng #{groupId}.", new { groupId }, "GROUP_NOT_FOUND");
            var cats = await CatalogTree.LoadAsync(_db, ct);
            string? categoryName = null;
            if (categoryId is int cid)
            {
                if (!cats.TryGetValue(cid, out var cat) || cat.IsDeleted)
                    throw new NotFoundException($"Không tìm thấy danh mục #{cid}.", new { categoryId = cid }, "CATEGORY_NOT_FOUND");
                var laptopId = await LaptopGroupIdAsync(ct);
                var catGroup = CatalogTree.GroupOf(cats, cid, laptopId);
                if (catGroup != groupId)
                    throw new BusinessRuleException("CategoryNotInGroup",
                        $"Danh mục #{cid} thuộc nhóm #{catGroup}, không thuộc nhóm {group.Code}.",
                        new { categoryId = cid, categoryGroupId = catGroup, groupId }, "CATEGORY_NOT_IN_GROUP");
                categoryName = cat.Name;
            }
            return (group, categoryName, cats);
        }

        public async Task<AttributeSetDto> GetAttributeSetAsync(int groupId, int? categoryId, CancellationToken ct = default)
        {
            var (group, categoryName, cats) = await ValidateScopeAsync(groupId, categoryId, ct);
            var rows = await ScopeQuery(groupId, categoryId).AsNoTracking().Include(b => b.Attribute)
                .OrderBy(b => b.DisplayOrder).ThenBy(b => b.AttributeId)
                .ToListAsync(ct);
            var dto = new AttributeSetDto
            {
                GroupId = group.Id,
                GroupCode = group.Code,
                CategoryId = categoryId,
                CategoryName = categoryName,
                Items = rows.Select(ToBindingDto).ToList(),
            };
            if (categoryId != null)
                dto.Effective = (await EffectiveBindingsAsync(groupId, categoryId, cats, ct)).Select(ToBindingDto).ToList();
            return dto;
        }

        /// <summary>Mẫu hiển thị: tối đa 100 ký tự, chỉ placeholder {value}.</summary>
        private static string? NormalizeTemplate(string? template, out string? error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(template)) return null;
            var t = template.Trim();
            if (t.Length > 100) error = "Mẫu hiển thị tối đa 100 ký tự.";
            var rest = t.Replace("{value}", "", StringComparison.Ordinal);
            if (rest.Contains('{') || rest.Contains('}'))
                error = "Mẫu hiển thị chỉ được dùng placeholder {value} (ví dụ \"RAM {value}\").";
            return t;
        }

        public async Task<AttributeSetDto> ReplaceAttributeSetAsync(int actorUserId, int groupId, int? categoryId,
            ReplaceAttributeSetRequest request, CancellationToken ct = default)
        {
            var (group, _, _) = await ValidateScopeAsync(groupId, categoryId, ct);
            var items = request?.Items ?? new List<AttributeBindingInput>();
            if (items.Count > MaxBindings)
                throw new ValidationException($"Tối đa {MaxBindings} thuộc tính cho một bộ.", code: "INVALID_ATTRIBUTE_SET");

            var ids = items.Where(i => i?.AttributeId is > 0).Select(i => i.AttributeId!.Value).Distinct().ToList();
            var codes = items.Where(i => i != null && i.AttributeId is not > 0 && !string.IsNullOrWhiteSpace(i.AttributeCode))
                .Select(i => i.AttributeCode!.Trim().ToLowerInvariant()).Distinct().ToList();
            var attrs = await _db.ProductAttributes.AsNoTracking()
                .Where(a => ids.Contains(a.Id) || codes.Contains(a.Slug))
                .ToListAsync(ct);

            var errors = new Dictionary<string, List<string>>();
            var seen = new HashSet<int>();
            var entities = new List<(CategoryAttribute Entity, bool Comparable)>();
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var key = $"items[{i}]";
                if (item == null) { AddError(errors, key, "Thiếu dữ liệu."); continue; }
                var attr = ResolveAttribute(attrs, item.AttributeId, item.AttributeCode);
                if (attr == null)
                {
                    AddError(errors, key, $"Thuộc tính \"{(item.AttributeId is > 0 ? item.AttributeId.ToString() : item.AttributeCode)}\" không tồn tại.");
                    continue;
                }
                if (!seen.Add(attr.Id)) { AddError(errors, key, $"Thuộc tính \"{attr.Slug}\" bị lặp."); continue; }

                var section = Clean(item.Section);
                if (section is { Length: > 100 }) AddError(errors, key, "Section tối đa 100 ký tự.");
                var template = NormalizeTemplate(item.DisplayTemplate, out var templateError);
                if (templateError != null) AddError(errors, key, templateError);
                if (item.IsVariantOption && !AttributeDataTypes.UsesValueList(attr.DataType))
                    AddError(errors, key, $"Thuộc tính \"{attr.Slug}\" kiểu {attr.DataType} không làm trục biến thể được (chỉ Option/MultiOption).");

                entities.Add((new CategoryAttribute
                {
                    GroupId = groupId,
                    CategoryId = categoryId,
                    AttributeId = attr.Id,
                    Section = section,
                    DisplayOrder = item.DisplayOrder ?? i + 1,
                    IsRequired = item.IsRequired,
                    IsFilterable = item.IsFilterable,
                    IsComparable = true, // default DB = 1: đặt false sau khi chèn
                    ShowOnCard = item.ShowOnCard,
                    IsVariantOption = item.IsVariantOption,
                    DisplayTemplate = template,
                }, item.IsComparable));
            }
            ThrowIfErrors(errors, "Bộ thuộc tính không hợp lệ.", "INVALID_ATTRIBUTE_SET");

            var oldRows = await ScopeQuery(groupId, categoryId).AsNoTracking()
                .OrderBy(b => b.DisplayOrder).ThenBy(b => b.AttributeId)
                .Select(b => new
                {
                    attribute = b.Attribute.Slug, b.Section, b.DisplayOrder, b.IsRequired, b.IsFilterable, b.IsComparable,
                    b.ShowOnCard, b.IsVariantOption, b.DisplayTemplate,
                })
                .ToListAsync(ct);

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await ScopeQuery(groupId, categoryId).ExecuteDeleteAsync(ct);
            foreach (var (entity, _) in entities) _db.CategoryAttributes.Add(entity);
            await SaveAsync(ct);
            if (entities.Any(e => !e.Comparable))
            {
                foreach (var e in entities.Where(e => !e.Comparable)) e.Entity.IsComparable = false;
                await SaveAsync(ct);
            }

            var codeOf = attrs.ToDictionary(a => a.Id, a => a.Slug);
            _audit.Add(AuditBindings, $"{groupId}:{(categoryId?.ToString() ?? "*")}", "REPLACE",
                new { group = group.Code, categoryId, items = oldRows },
                new
                {
                    group = group.Code, categoryId,
                    items = entities.Select(e => new
                    {
                        attribute = codeOf[e.Entity.AttributeId], e.Entity.Section, e.Entity.DisplayOrder, e.Entity.IsRequired,
                        e.Entity.IsFilterable, IsComparable = e.Comparable, e.Entity.ShowOnCard, e.Entity.IsVariantOption, e.Entity.DisplayTemplate,
                    }),
                },
                Actor(actorUserId));
            await SaveAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Attribute set group {Group} category {Category} replaced ({Count} rows) by user {User}",
                group.Code, categoryId, entities.Count, actorUserId);
            return await GetAttributeSetAsync(groupId, categoryId, ct);
        }

        private static ProductAttribute? ResolveAttribute(IEnumerable<ProductAttribute> attrs, int? id, string? code)
        {
            if (id is > 0)
            {
                var byId = attrs.FirstOrDefault(a => a.Id == id);
                if (byId != null && !string.IsNullOrWhiteSpace(code) && !string.Equals(byId.Slug, code.Trim(), StringComparison.OrdinalIgnoreCase))
                    return null; // id và mã không khớp nhau
                return byId;
            }
            if (string.IsNullOrWhiteSpace(code)) return null;
            var c = code.Trim();
            return attrs.FirstOrDefault(a => string.Equals(a.Slug, c, StringComparison.OrdinalIgnoreCase));
        }

        // ═══════════════════════════════════════════════════════════════ Thông số sản phẩm

        private sealed record SpecContext(
            Dictionary<int, CatalogTree.CatRow> Cats, int GroupId, string GroupCode, int LaptopGroupId, List<CategoryAttribute> Bindings);

        private async Task<SpecContext> LoadSpecContextAsync(int? categoryId, CancellationToken ct)
        {
            var cats = await CatalogTree.LoadAsync(_db, ct);
            var groups = await _db.ProductGroups.AsNoTracking().Select(g => new { g.Id, g.Code }).ToListAsync(ct);
            var laptopId = groups.FirstOrDefault(g => g.Code == ProductGroupCodes.Laptop)?.Id ?? 0;
            var groupId = CatalogTree.GroupOf(cats, categoryId, laptopId);
            var groupCode = groups.FirstOrDefault(g => g.Id == groupId)?.Code ?? ProductGroupCodes.Default;
            var bindings = await EffectiveBindingsAsync(groupId, categoryId, cats, ct);
            return new SpecContext(cats, groupId, groupCode, laptopId, bindings);
        }

        private sealed class LegacySpec
        {
            public string? CPU, GPU, RAM, Storage, Screen, Battery, Weight, OS, Ports;
        }

        // Laptop cũ: cột ProductSpecifications ↔ mã thuộc tính (mục 3.3 thiết kế) — giống CatalogService
        private static string? LegacyValue(LegacySpec? l, string code) => l == null ? null : code switch
        {
            "cpu" => l.CPU, "gpu" => l.GPU, "ram" => l.RAM, "ssd" => l.Storage, "man-hinh" => l.Screen,
            "pin" => l.Battery, "khoi-luong" => l.Weight, "he-dieu-hanh" => l.OS, "cong-ket-noi" => l.Ports,
            _ => null,
        };

        public async Task<AdminProductSpecsDto> GetProductSpecsAsync(int productId, CancellationToken ct = default)
        {
            var product = await _db.Products.AsNoTracking().Where(p => p.Id == productId)
                              .Select(p => new { p.Id, p.Name, p.CategoryId })
                              .FirstOrDefaultAsync(ct)
                          ?? throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");
            var ctx = await LoadSpecContextAsync(product.CategoryId, ct);

            var values = await _db.ProductSpecValues.AsNoTracking().Where(v => v.ProductId == productId)
                .OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                .Select(v => new
                {
                    v.AttributeId, v.AttributeValueId, v.TextValue, v.NumberValue, v.BoolValue,
                    OptionValue = v.AttributeValue != null ? v.AttributeValue.Value : null,
                    OptionSlug = v.AttributeValue != null ? v.AttributeValue.Slug : null,
                })
                .ToListAsync(ct);
            var variantAttrIds = (await VariantOptionAttributeIdsAsync(productId, ct)).ToHashSet();
            LegacySpec? legacy = null;
            if (ctx.GroupId == ctx.LaptopGroupId)
                legacy = await _db.ProductSpecifications.AsNoTracking().Where(s => s.ProductId == productId).OrderBy(s => s.Id)
                    .Select(s => new LegacySpec
                    {
                        CPU = s.CPU, GPU = s.GPU, RAM = s.RAM, Storage = s.Storage, Screen = s.Screen,
                        Battery = s.Battery, Weight = s.Weight, OS = s.OS, Ports = s.Ports,
                    })
                    .FirstOrDefaultAsync(ct);

            var boundIds = ctx.Bindings.Select(b => b.AttributeId).ToHashSet();
            var unboundIds = values.Select(v => v.AttributeId).Where(id => !boundIds.Contains(id)).Distinct().ToList();
            var unboundAttrs = unboundIds.Count == 0
                ? new List<ProductAttribute>()
                : await _db.ProductAttributes.AsNoTracking().Where(a => unboundIds.Contains(a.Id)).ToListAsync(ct);
            var listAttrIds = ctx.Bindings.Where(b => AttributeDataTypes.UsesValueList(b.Attribute.DataType)).Select(b => b.AttributeId).ToList();
            var options = listAttrIds.Count == 0
                ? new List<ProductAttributeValue>()
                : await _db.ProductAttributeValues.AsNoTracking().Where(v => listAttrIds.Contains(v.AttributeId))
                    .OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id).ToListAsync(ct);

            AdminSpecAttributeDto Build(ProductAttribute attr, CategoryAttribute? binding)
            {
                var mine = values.Where(v => v.AttributeId == attr.Id).ToList();
                var dto = new AdminSpecAttributeDto
                {
                    AttributeId = attr.Id,
                    Code = attr.Slug,
                    Name = attr.Name,
                    DataType = attr.DataType,
                    Unit = attr.Unit,
                    MinValue = attr.MinValue,
                    MaxValue = attr.MaxValue,
                    Section = binding?.Section,
                    DisplayOrder = binding?.DisplayOrder ?? 0,
                    IsRequired = binding?.IsRequired ?? false,
                    IsVariantOption = binding?.IsVariantOption ?? false,
                    DisplayTemplate = binding?.DisplayTemplate,
                    Bound = binding != null,
                    Options = options.Where(o => o.AttributeId == attr.Id)
                        .Select(o => new AttributeOptionDto { Id = o.Id, Value = o.Value, Slug = o.Slug, DisplayOrder = o.DisplayOrder })
                        .ToList(),
                    HasValue = mine.Count > 0,
                    ValueIds = mine.Where(v => v.AttributeValueId != null).Select(v => v.AttributeValueId!.Value).ToList(),
                    ValueSlugs = mine.Where(v => v.OptionSlug != null).Select(v => v.OptionSlug!).ToList(),
                    Values = mine.Where(v => v.OptionValue != null).Select(v => v.OptionValue!).ToList(),
                    Text = mine.Select(v => v.TextValue).FirstOrDefault(t => t != null),
                    Number = mine.Select(v => v.NumberValue).FirstOrDefault(n => n != null),
                    Bool = mine.Select(v => v.BoolValue).FirstOrDefault(b => b != null),
                };
                if (legacy != null && LegacyValue(legacy, attr.Slug) is { Length: > 0 } lv)
                    dto.LegacyValue = lv.Trim();
                return dto;
            }

            var result = new AdminProductSpecsDto
            {
                ProductId = product.Id,
                ProductName = product.Name,
                CategoryId = product.CategoryId,
                GroupId = ctx.GroupId,
                GroupCode = ctx.GroupCode,
                Attributes = ctx.Bindings.Select(b => Build(b.Attribute, b)).ToList(),
                UnboundValues = unboundAttrs.OrderBy(a => a.Name).Select(a => Build(a, null)).ToList(),
            };
            result.MissingRequired = result.Attributes
                .Where(a => a.IsRequired && !a.HasValue && a.LegacyValue == null
                            && !(a.IsVariantOption && variantAttrIds.Contains(a.AttributeId)))
                .Select(a => a.Code)
                .ToList();
            return result;
        }

        private async Task<List<int>> VariantOptionAttributeIdsAsync(int productId, CancellationToken ct) =>
            await _db.ProductVariants.AsNoTracking()
                .Where(v => v.ProductId == productId && v.IsActive)
                .SelectMany(v => v.AttributeValue.Select(a => a.AttributeId))
                .Distinct()
                .ToListAsync(ct);

        public async Task<AdminProductSpecsDto> ReplaceProductSpecsAsync(int actorUserId, int productId,
            IReadOnlyList<ProductSpecInput> items, bool draft, CancellationToken ct = default)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
                          ?? throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");
            items ??= Array.Empty<ProductSpecInput>();
            if (items.Count > MaxSpecItems)
                throw new ValidationException($"Tối đa {MaxSpecItems} thông số.", code: "INVALID_SPECS");

            var ctx = await LoadSpecContextAsync(product.CategoryId, ct);
            var bindingByAttr = ctx.Bindings.ToDictionary(b => b.AttributeId);

            var ids = items.Where(i => i?.AttributeId is > 0).Select(i => i.AttributeId!.Value).Distinct().ToList();
            var codes = items.Where(i => i != null && i.AttributeId is not > 0 && !string.IsNullOrWhiteSpace(i.AttributeCode))
                .Select(i => i.AttributeCode!.Trim().ToLowerInvariant()).Distinct().ToList();
            var attrs = await _db.ProductAttributes.AsNoTracking()
                .Where(a => ids.Contains(a.Id) || codes.Contains(a.Slug))
                .ToListAsync(ct);
            var listAttrIds = attrs.Where(a => AttributeDataTypes.UsesValueList(a.DataType)).Select(a => a.Id).ToList();
            var allOptions = listAttrIds.Count == 0
                ? new List<ProductAttributeValue>()
                : await _db.ProductAttributeValues.AsNoTracking().Where(v => listAttrIds.Contains(v.AttributeId)).ToListAsync(ct);

            var unknown = new List<string>();
            var errors = new Dictionary<string, List<string>>();
            var seen = new HashSet<int>();
            var rows = new List<ProductSpecValue>();
            var newSnapshot = new List<object>();

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var key = $"[{i}]";
                if (item == null) { AddError(errors, key, "Thiếu dữ liệu."); continue; }
                var label = item.AttributeId is > 0 ? $"#{item.AttributeId}" : (item.AttributeCode ?? "").Trim();
                if (item.AttributeId is not > 0 && string.IsNullOrWhiteSpace(item.AttributeCode))
                {
                    AddError(errors, key, "Cần attributeId hoặc attributeCode.");
                    continue;
                }
                var attr = ResolveAttribute(attrs, item.AttributeId, item.AttributeCode);
                if (attr == null || !bindingByAttr.TryGetValue(attr.Id, out var binding))
                {
                    unknown.Add(attr?.Slug ?? label);
                    continue;
                }
                key = $"[{i}] {attr.Slug}";
                if (!seen.Add(attr.Id)) { AddError(errors, key, "Thuộc tính bị lặp."); continue; }

                var hasText = !string.IsNullOrWhiteSpace(item.Text);
                var hasNumber = item.Number.HasValue;
                var hasBool = item.Bool.HasValue;
                var valueIds = (item.ValueIds ?? new List<int>()).Distinct().ToList();
                var valueSlugs = (item.ValueSlugs ?? new List<string>()).Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var hasValues = valueIds.Count + valueSlugs.Count > 0;
                var order = binding.DisplayOrder;

                switch (attr.DataType)
                {
                    case AttributeDataTypes.Text:
                        if (hasNumber || hasBool || hasValues) { AddError(errors, key, "Kiểu Text: chỉ dùng trường text."); break; }
                        if (!hasText) break;
                        var text = item.Text!.Trim();
                        if (text.Length > 500) { AddError(errors, key, "Giá trị tối đa 500 ký tự."); break; }
                        rows.Add(new ProductSpecValue { ProductId = productId, AttributeId = attr.Id, TextValue = text, DisplayOrder = order });
                        newSnapshot.Add(new { code = attr.Slug, text });
                        break;

                    case AttributeDataTypes.Number:
                        if (hasText || hasBool || hasValues) { AddError(errors, key, "Kiểu Number: chỉ dùng trường number."); break; }
                        if (!hasNumber) break;
                        var number = Math.Round(item.Number!.Value, 4, MidpointRounding.AwayFromZero);
                        if (Math.Abs(number) >= 100_000_000_000_000m) { AddError(errors, key, "Số quá lớn."); break; }
                        if (attr.MinValue is decimal min && number < min) { AddError(errors, key, $"Giá trị phải ≥ {min.ToString(CultureInfo.InvariantCulture)}{UnitSuffix(attr)}."); break; }
                        if (attr.MaxValue is decimal max && number > max) { AddError(errors, key, $"Giá trị phải ≤ {max.ToString(CultureInfo.InvariantCulture)}{UnitSuffix(attr)}."); break; }
                        rows.Add(new ProductSpecValue { ProductId = productId, AttributeId = attr.Id, NumberValue = number, DisplayOrder = order });
                        newSnapshot.Add(new { code = attr.Slug, number });
                        break;

                    case AttributeDataTypes.Boolean:
                        if (hasText || hasNumber || hasValues) { AddError(errors, key, "Kiểu Boolean: chỉ dùng trường bool."); break; }
                        if (!hasBool) break;
                        rows.Add(new ProductSpecValue { ProductId = productId, AttributeId = attr.Id, BoolValue = item.Bool, DisplayOrder = order });
                        newSnapshot.Add(new { code = attr.Slug, @bool = item.Bool });
                        break;

                    case AttributeDataTypes.Option:
                    case AttributeDataTypes.MultiOption:
                    {
                        if (hasText || hasNumber || hasBool) { AddError(errors, key, $"Kiểu {attr.DataType}: chỉ dùng valueIds hoặc valueSlugs."); break; }
                        if (!hasValues) break;
                        var options = allOptions.Where(o => o.AttributeId == attr.Id).ToList();
                        var picked = new List<ProductAttributeValue>();
                        foreach (var vid in valueIds)
                        {
                            var o = options.FirstOrDefault(x => x.Id == vid);
                            if (o == null) AddError(errors, key, $"Giá trị #{vid} không thuộc thuộc tính \"{attr.Slug}\".");
                            else if (picked.All(p => p.Id != o.Id)) picked.Add(o);
                        }
                        foreach (var slug in valueSlugs)
                        {
                            var o = options.FirstOrDefault(x => string.Equals(x.Slug, slug, StringComparison.OrdinalIgnoreCase));
                            if (o == null) AddError(errors, key, $"Giá trị \"{slug}\" không thuộc thuộc tính \"{attr.Slug}\" (thêm giá trị trước qua POST /api/v1/product-attributes/{attr.Id}/values).");
                            else if (picked.All(p => p.Id != o.Id)) picked.Add(o);
                        }
                        if (errors.ContainsKey(key)) break;
                        if (attr.DataType == AttributeDataTypes.Option && picked.Count != 1)
                        {
                            AddError(errors, key, "Kiểu Option: chọn đúng một giá trị.");
                            break;
                        }
                        foreach (var o in picked)
                            rows.Add(new ProductSpecValue { ProductId = productId, AttributeId = attr.Id, AttributeValueId = o.Id, DisplayOrder = order });
                        newSnapshot.Add(new { code = attr.Slug, values = picked.Select(p => p.Slug ?? p.Value).ToList() });
                        break;
                    }

                    default:
                        AddError(errors, key, $"Kiểu dữ liệu \"{attr.DataType}\" không hỗ trợ.");
                        break;
                }
            }

            if (unknown.Count > 0)
                throw new BusinessRuleException("AttributeNotInGroup",
                    $"Thuộc tính không thuộc bộ thuộc tính của nhóm {ctx.GroupCode}: {string.Join(", ", unknown.Distinct())}.",
                    new { group = ctx.GroupCode, attributes = unknown.Distinct().ToList() }, "ATTRIBUTE_NOT_IN_GROUP");
            ThrowIfErrors(errors, "Thông số không hợp lệ.", "INVALID_SPECS");

            if (!draft)
            {
                var provided = rows.Select(r => r.AttributeId).ToHashSet();
                var variantAttrIds = (await VariantOptionAttributeIdsAsync(productId, ct)).ToHashSet();
                LegacySpec? legacy = null;
                if (ctx.GroupId == ctx.LaptopGroupId)
                    legacy = await _db.ProductSpecifications.AsNoTracking().Where(s => s.ProductId == productId).OrderBy(s => s.Id)
                        .Select(s => new LegacySpec
                        {
                            CPU = s.CPU, GPU = s.GPU, RAM = s.RAM, Storage = s.Storage, Screen = s.Screen,
                            Battery = s.Battery, Weight = s.Weight, OS = s.OS, Ports = s.Ports,
                        })
                        .FirstOrDefaultAsync(ct);
                var missing = ctx.Bindings
                    .Where(b => b.IsRequired && !provided.Contains(b.AttributeId)
                                && !(b.IsVariantOption && variantAttrIds.Contains(b.AttributeId))
                                && string.IsNullOrWhiteSpace(LegacyValue(legacy, b.Attribute.Slug)))
                    .Select(b => new { code = b.Attribute.Slug, name = b.Attribute.Name })
                    .ToList();
                if (missing.Count > 0)
                    throw new BusinessRuleException("RequiredSpecsMissing",
                        $"Thiếu thông số bắt buộc của nhóm {ctx.GroupCode}: {string.Join(", ", missing.Select(m => m.name))}. Gửi ?draft=true để lưu nháp.",
                        new { group = ctx.GroupCode, missing }, "REQUIRED_SPECS_MISSING");
            }

            var oldSnapshot = await _db.ProductSpecValues.AsNoTracking().Where(v => v.ProductId == productId)
                .OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                .Select(v => new
                {
                    code = v.Attribute.Slug,
                    value = v.AttributeValue != null ? (v.AttributeValue.Slug ?? v.AttributeValue.Value) : null,
                    text = v.TextValue, number = v.NumberValue, @bool = v.BoolValue,
                })
                .ToListAsync(ct);

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.ProductSpecValues.Where(v => v.ProductId == productId).ExecuteDeleteAsync(ct);
            _db.ProductSpecValues.AddRange(rows);
            product.UpdatedAt = DateTime.UtcNow;
            _audit.Add(AuditProduct, productId.ToString(), "SPECS", new { specs = oldSnapshot }, new { group = ctx.GroupCode, draft, specs = newSnapshot }, Actor(actorUserId));
            await SaveAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("Specs of product {ProductId} replaced ({Count} rows, draft={Draft}) by user {User}", productId, rows.Count, draft, actorUserId);
            return await GetProductSpecsAsync(productId, ct);
        }

        private static string UnitSuffix(ProductAttribute a) => string.IsNullOrWhiteSpace(a.Unit) ? "" : " " + a.Unit;

        // ═══════════════════════════════════════════════════════════════ Giá / khuyến mãi / nổi bật

        public async Task<ProductPricingDto> GetPricingAsync(int productId, CancellationToken ct = default)
        {
            var product = await _db.Products.AsNoTracking().Where(p => p.Id == productId)
                              .Select(p => new { p.Id, p.Name, p.Price, p.Discount, p.IsFeatured })
                              .FirstOrDefaultAsync(ct)
                          ?? throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");
            var variants = await _db.ProductVariants.AsNoTracking().Where(v => v.ProductId == productId)
                .OrderByDescending(v => v.IsActive).ThenByDescending(v => v.IsDefault).ThenBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                .Select(v => new VariantPricingDto
                {
                    Id = v.Id, Sku = v.SKU, Name = v.Name, Price = v.Price, CompareAtPrice = v.CompareAtPrice,
                    IsDefault = v.IsDefault, IsActive = v.IsActive,
                })
                .ToListAsync(ct);
            var active = variants.Where(v => v.IsActive).ToList();
            var rep = PickRepresentative(active, v => v.IsDefault, v => v.Price, v => v.Id);
            return new ProductPricingDto
            {
                ProductId = product.Id,
                ProductName = product.Name,
                HasVariants = active.Count > 0,
                ListPrice = product.Price,
                DiscountPercent = product.Discount ?? 0,
                FinalPrice = rep != null ? rep.Price : CatalogPricing.ProductFinalPrice(product.Price, product.Discount),
                IsFeatured = product.IsFeatured,
                Variants = variants,
            };
        }

        public async Task<ProductPricingDto> UpdatePricingAsync(int actorUserId, int productId, UpdateProductPricingRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ValidationException("Thiếu dữ liệu giá.", code: "INVALID_PRICING");
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
                          ?? throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");
            var variants = await _db.ProductVariants.Where(v => v.ProductId == productId).ToListAsync(ct);
            var hasActiveVariants = variants.Any(v => v.IsActive);
            var wantsProductPrice = request.ListPrice.HasValue || request.DiscountPercent.HasValue;
            var variantInputs = request.Variants ?? new List<VariantPriceInput>();
            if (!wantsProductPrice && variantInputs.Count == 0)
                throw new ValidationException("Không có giá nào để cập nhật (listPrice, discountPercent hoặc variants).", code: "INVALID_PRICING");

            var errors = new Dictionary<string, List<string>>();
            if (wantsProductPrice && hasActiveVariants)
                throw new ValidationException("Sản phẩm có biến thể đang bán: giá lấy theo từng biến thể — gửi variants[{id, price, compareAtPrice}].",
                    new { productId }, code: "PRODUCT_HAS_VARIANTS");
            if (request.ListPrice is decimal lp && (lp < 0 || !HasMaxDecimals(lp, 2)))
                AddError(errors, "listPrice", "Giá niêm yết phải ≥ 0, tối đa 2 chữ số thập phân.");
            if (request.DiscountPercent is decimal dp && (dp < 0 || dp > 100 || !HasMaxDecimals(dp, 2)))
                AddError(errors, "discountPercent", "Phần trăm giảm phải trong khoảng 0–100, tối đa 2 chữ số thập phân.");

            var seen = new HashSet<int>();
            var prepared = new List<(ProductVariant Variant, decimal Price, decimal? Compare)>();
            for (var i = 0; i < variantInputs.Count; i++)
            {
                var input = variantInputs[i];
                var key = $"variants[{i}]";
                if (input == null) { AddError(errors, key, "Thiếu dữ liệu."); continue; }
                var variant = variants.FirstOrDefault(v => v.Id == input.Id);
                if (variant == null) { AddError(errors, key, $"Biến thể #{input.Id} không thuộc sản phẩm #{productId}."); continue; }
                if (!seen.Add(input.Id)) { AddError(errors, key, $"Biến thể #{input.Id} bị lặp."); continue; }
                var compare = input.CompareAtPrice is > 0 ? input.CompareAtPrice : null;
                if (input.Price < 0 || !HasMaxDecimals(input.Price, 2)) AddError(errors, key, "Giá bán phải ≥ 0, tối đa 2 chữ số thập phân.");
                else if (compare is decimal c && (!HasMaxDecimals(c, 2) || c < input.Price))
                    AddError(errors, key, "Giá niêm yết (compareAtPrice) phải ≥ giá bán, tối đa 2 chữ số thập phân.");
                prepared.Add((variant, input.Price, compare));
            }
            ThrowIfErrors(errors, "Giá không hợp lệ.", "INVALID_PRICING");

            var oldPrice = product.Price;
            var oldDiscount = product.Discount;
            var variantChanges = new List<object>();

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var now = DateTime.UtcNow;
            if (request.ListPrice is decimal newList) product.Price = newList;
            if (request.DiscountPercent is decimal newDiscount) product.Discount = newDiscount;
            foreach (var (variant, price, compare) in prepared)
            {
                if (variant.Price == price && variant.CompareAtPrice == compare) continue;
                variantChanges.Add(new
                {
                    id = variant.Id, sku = variant.SKU,
                    oldPrice = variant.Price, newPrice = price,
                    oldCompareAtPrice = variant.CompareAtPrice, newCompareAtPrice = compare,
                });
                variant.Price = price;
                variant.CompareAtPrice = compare;
                variant.UpdatedAt = now;
            }
            await SaveAsync(ct);
            await SyncPriceMirrorAsync(product, ct);

            var productChanged = oldPrice != product.Price || (oldDiscount ?? 0) != (product.Discount ?? 0);
            if (productChanged || variantChanges.Count > 0)
            {
                product.UpdatedAt = now;
                _audit.Add(AuditProduct, productId.ToString(), "PRICING",
                    new { price = oldPrice, discount = oldDiscount },
                    new { price = product.Price, discount = product.Discount, variants = variantChanges },
                    Actor(actorUserId));
                LogPriceChange(product, oldPrice, oldDiscount, variantChanges, actorUserId, "admin-pricing");
                await SaveAsync(ct);
            }
            await tx.CommitAsync(ct);
            return await GetPricingAsync(productId, ct);
        }

        public async Task<ProductFeaturedDto> SetFeaturedAsync(int actorUserId, int productId, bool isFeatured, CancellationToken ct = default)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
                          ?? throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");
            if (product.IsFeatured != isFeatured)
            {
                product.IsFeatured = isFeatured;
                product.UpdatedAt = DateTime.UtcNow;
                _audit.Add(AuditProduct, productId.ToString(), "FEATURED", new { isFeatured = !isFeatured }, new { isFeatured }, Actor(actorUserId));
                await SaveAsync(ct);
            }
            return new ProductFeaturedDto { ProductId = productId, IsFeatured = isFeatured };
        }

        /// <summary>Biến thể đại diện giống CatalogService: duy nhất → mặc định duy nhất → rẻ nhất.</summary>
        private static T? PickRepresentative<T>(IReadOnlyList<T> active, Func<T, bool> isDefault, Func<T, decimal> price, Func<T, int> id)
            where T : class
        {
            if (active.Count == 0) return null;
            if (active.Count == 1) return active[0];
            var defaults = active.Where(isDefault).ToList();
            return defaults.Count == 1 ? defaults[0] : active.OrderBy(price).ThenBy(id).First();
        }

        /// <summary>
        /// Products.Price/Discount = giá niêm yết / % (2 chữ số) của biến thể đại diện. Gọi sau SaveChanges (đọc toàn bộ biến thể,
        /// identity resolution giữ giá trị đang sửa). Trả true nếu bản sao thay đổi (chưa lưu).
        /// </summary>
        private async Task<bool> SyncPriceMirrorAsync(Product product, CancellationToken ct)
        {
            var variants = await _db.ProductVariants.Where(v => v.ProductId == product.Id).ToListAsync(ct);
            var rep = PickRepresentative(variants.Where(v => v.IsActive).ToList(), v => v.IsDefault, v => v.Price, v => v.Id);
            if (rep == null) return false;
            var list = CatalogPricing.VariantListPrice(rep.Price, rep.CompareAtPrice);
            var discount = Math.Round(CatalogPricing.ExactDiscountPercent(list, rep.Price), 2, MidpointRounding.AwayFromZero);
            if (product.Price == list && (product.Discount ?? 0) == discount) return false;
            product.Price = list;
            product.Discount = discount;
            product.UpdatedAt = DateTime.UtcNow;
            return true;
        }

        /// <summary>
        /// Products.InStock theo quy tắc chung (tài liệu 09 §1, giống OrderPlacementService.SyncMirrorsAsync):
        /// có dòng tồn biến thể → tổng các dòng biến thể (dòng cấp sản phẩm cũ không cộng); không có → dòng cấp sản phẩm.
        /// StockLedger.Apply cộng chênh lệch nên lệch ở lần chuyển từ tồn cấp sản phẩm sang biến thể. Gọi sau SaveChanges.
        /// </summary>
        private async Task SyncStockMirrorAsync(Product product, CancellationToken ct)
        {
            var rows = await _db.Inventories.AsNoTracking().Where(i => i.ProductId == product.Id)
                .Select(i => new { i.VariantId, i.CurrentStock }).ToListAsync(ct);
            if (rows.Count == 0) return;
            var total = rows.Any(r => r.VariantId != null)
                ? rows.Where(r => r.VariantId != null).Sum(r => r.CurrentStock)
                : rows.Sum(r => r.CurrentStock);
            if (product.InStock != total) product.InStock = total;
        }

        /// <summary>Ghi ActivityLogs PRICE_CHANGED — định dạng đọc được bởi GET Products/GetPriceHistory/{id}.</summary>
        private void LogPriceChange(Product product, decimal oldPrice, decimal? oldDiscount, IReadOnlyCollection<object>? variantChanges, int actorUserId, string source)
        {
            _db.ActivityLogs.Add(new ActivityLog
            {
                UserId = Actor(actorUserId),
                EventType = PriceChangedEvent,
                Metadata = JsonSerializer.Serialize(new
                {
                    productId = product.Id,
                    productName = product.Name,
                    oldPrice,
                    newPrice = product.Price,
                    oldDiscount,
                    newDiscount = product.Discount,
                    variants = variantChanges is { Count: > 0 } ? variantChanges : null,
                    source,
                }),
                CreatedAt = DateTime.UtcNow,
            });
        }

        // ═══════════════════════════════════════════════════════════════ Thuộc tính + giá trị

        private static string? NormalizeDataType(string? raw) =>
            AttributeDataTypes.All.FirstOrDefault(t => string.Equals(t, raw?.Trim(), StringComparison.OrdinalIgnoreCase));

        private static ProductAttributeValueDto ToValueDto(ProductAttributeValue v, ProductAttribute a) => new()
        {
            Id = v.Id,
            AttributeId = a.Id,
            AttributeName = a.Name,
            AttributeCode = a.Slug,
            Value = v.Value,
            Slug = v.Slug,
            DisplayOrder = v.DisplayOrder,
        };

        private static object AttributeSnapshot(ProductAttribute a) =>
            new { a.Name, a.Slug, a.DataType, a.Unit, a.Description, a.MinValue, a.MaxValue, a.IsActive };

        public async Task<List<ProductAttributeDto>> GetAttributesAsync(bool includeInactive, CancellationToken ct = default)
        {
            var q = _db.ProductAttributes.AsNoTracking();
            if (!includeInactive) q = q.Where(a => a.IsActive);
            return await q.OrderBy(a => a.Name).ThenBy(a => a.Id)
                .Select(a => new ProductAttributeDto
                {
                    Id = a.Id,
                    Name = a.Name,
                    Slug = a.Slug,
                    IsActive = a.IsActive,
                    DataType = a.DataType,
                    Unit = a.Unit,
                    Description = a.Description,
                    MinValue = a.MinValue,
                    MaxValue = a.MaxValue,
                    Values = a.ProductAttributeValues.OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                        .Select(v => new ProductAttributeValueDto
                        {
                            Id = v.Id, AttributeId = a.Id, AttributeName = a.Name, AttributeCode = a.Slug,
                            Value = v.Value, Slug = v.Slug, DisplayOrder = v.DisplayOrder,
                        }).ToList(),
                })
                .ToListAsync(ct);
        }

        private async Task<ProductAttributeDto> GetAttributeDtoAsync(int id, CancellationToken ct) =>
            (await _db.ProductAttributes.AsNoTracking().Where(a => a.Id == id)
                .Select(a => new ProductAttributeDto
                {
                    Id = a.Id, Name = a.Name, Slug = a.Slug, IsActive = a.IsActive, DataType = a.DataType, Unit = a.Unit,
                    Description = a.Description, MinValue = a.MinValue, MaxValue = a.MaxValue,
                    Values = a.ProductAttributeValues.OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                        .Select(v => new ProductAttributeValueDto
                        {
                            Id = v.Id, AttributeId = a.Id, AttributeName = a.Name, AttributeCode = a.Slug,
                            Value = v.Value, Slug = v.Slug, DisplayOrder = v.DisplayOrder,
                        }).ToList(),
                })
                .FirstOrDefaultAsync(ct))!;

        /// <summary>Kiểm tra phần chung của tạo/sửa thuộc tính. Trả thông báo lỗi theo trường.</summary>
        private static void ValidateAttributeFields(Dictionary<string, List<string>> errors, string name, string slug, string dataType,
            string? unit, string? description, decimal? min, decimal? max)
        {
            if (name.Length == 0) AddError(errors, "name", "Tên thuộc tính là bắt buộc.");
            else if (name.Length > 50) AddError(errors, "name", "Tên thuộc tính tối đa 50 ký tự.");
            if (slug.Length == 0) AddError(errors, "slug", "Mã thuộc tính không hợp lệ (cần chữ hoặc số).");
            else if (slug.Length > 80) AddError(errors, "slug", "Mã thuộc tính tối đa 80 ký tự.");
            if (unit is { Length: > 20 }) AddError(errors, "unit", "Đơn vị tối đa 20 ký tự.");
            if (description is { Length: > 300 }) AddError(errors, "description", "Mô tả tối đa 300 ký tự.");
            if ((min.HasValue || max.HasValue) && dataType != AttributeDataTypes.Number)
                AddError(errors, "minValue", "MinValue/MaxValue chỉ dùng cho kiểu Number.");
            if (min is decimal a && max is decimal b && a > b)
                AddError(errors, "minValue", "MinValue phải ≤ MaxValue.");
        }

        public async Task<ProductAttributeDto> CreateAttributeAsync(int actorUserId, CreateAttributeDto dto, CancellationToken ct = default)
        {
            if (dto == null) throw new ValidationException("Thiếu dữ liệu thuộc tính.", code: "INVALID_ATTRIBUTE");
            var errors = new Dictionary<string, List<string>>();
            var name = (dto.Name ?? "").Trim();
            var slug = Truncate(Slugify(string.IsNullOrWhiteSpace(dto.Slug) ? name : dto.Slug), 80);
            var dataType = dto.DataType == null ? AttributeDataTypes.Option : NormalizeDataType(dto.DataType);
            if (dataType == null)
            {
                AddError(errors, "dataType", $"Kiểu dữ liệu phải là một trong: {string.Join(", ", AttributeDataTypes.All)}.");
                dataType = AttributeDataTypes.Option;
            }
            var unit = Clean(dto.Unit);
            var description = Clean(dto.Description);
            ValidateAttributeFields(errors, name, slug, dataType, unit, description, dto.MinValue, dto.MaxValue);
            ThrowIfErrors(errors, "Thuộc tính không hợp lệ.", "INVALID_ATTRIBUTE");

            if (await _db.ProductAttributes.AsNoTracking().AnyAsync(a => a.Slug == slug, ct))
                throw new ConflictException($"Mã thuộc tính \"{slug}\" đã tồn tại.", new { slug }, "ATTRIBUTE_SLUG_EXISTS");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var entity = new ProductAttribute
            {
                Name = name, Slug = slug, DataType = dataType, Unit = unit, Description = description,
                MinValue = dto.MinValue, MaxValue = dto.MaxValue, IsActive = true,
            };
            _db.ProductAttributes.Add(entity);
            await SaveAsync(ct);
            if (!dto.IsActive) entity.IsActive = false; // default DB = 1
            _audit.Add(AuditAttribute, entity.Id.ToString(), "CREATE", null, AttributeSnapshot(entity), Actor(actorUserId));
            await SaveAsync(ct);
            await tx.CommitAsync(ct);
            return await GetAttributeDtoAsync(entity.Id, ct);
        }

        public async Task<ProductAttributeDto> UpdateAttributeAsync(int actorUserId, int attributeId, UpdateAttributeDto dto, CancellationToken ct = default)
        {
            if (dto == null) throw new ValidationException("Thiếu dữ liệu thuộc tính.", code: "INVALID_ATTRIBUTE");
            var attr = await _db.ProductAttributes.FirstOrDefaultAsync(a => a.Id == attributeId, ct)
                       ?? throw new NotFoundException($"Không tìm thấy thuộc tính #{attributeId}.", new { attributeId }, "ATTRIBUTE_NOT_FOUND");
            var errors = new Dictionary<string, List<string>>();
            var name = dto.Name == null ? attr.Name : dto.Name.Trim();
            var slug = dto.Slug == null ? attr.Slug : Truncate(Slugify(dto.Slug), 80);
            var dataType = dto.DataType == null ? attr.DataType : NormalizeDataType(dto.DataType);
            if (dataType == null)
            {
                AddError(errors, "dataType", $"Kiểu dữ liệu phải là một trong: {string.Join(", ", AttributeDataTypes.All)}.");
                dataType = attr.DataType;
            }
            var unit = Clean(dto.Unit);
            var description = Clean(dto.Description);
            ValidateAttributeFields(errors, name, slug, dataType, unit, description, dto.MinValue, dto.MaxValue);
            ThrowIfErrors(errors, "Thuộc tính không hợp lệ.", "INVALID_ATTRIBUTE");

            if (!string.Equals(slug, attr.Slug, StringComparison.OrdinalIgnoreCase)
                && await _db.ProductAttributes.AsNoTracking().AnyAsync(a => a.Slug == slug && a.Id != attributeId, ct))
                throw new ConflictException($"Mã thuộc tính \"{slug}\" đã tồn tại.", new { slug }, "ATTRIBUTE_SLUG_EXISTS");

            if (dataType != attr.DataType)
            {
                var specCount = await _db.ProductSpecValues.AsNoTracking().CountAsync(v => v.AttributeId == attributeId, ct);
                if (specCount > 0)
                    throw new ConflictException($"Không đổi được kiểu dữ liệu: thuộc tính đang có {specCount} giá trị thông số sản phẩm.",
                        new { attributeId, from = attr.DataType, to = dataType, specCount }, "ATTRIBUTE_HAS_SPEC_VALUES");
                if (AttributeDataTypes.UsesValueList(attr.DataType) && !AttributeDataTypes.UsesValueList(dataType))
                {
                    if (await _db.ProductVariants.AsNoTracking().AnyAsync(v => v.AttributeValue.Any(av => av.AttributeId == attributeId), ct))
                        throw new ConflictException("Không đổi được kiểu dữ liệu: giá trị của thuộc tính đang dùng làm lựa chọn biến thể.",
                            new { attributeId, from = attr.DataType, to = dataType }, "ATTRIBUTE_USED_BY_VARIANTS");
                    if (await _db.CategoryAttributes.AsNoTracking().AnyAsync(b => b.AttributeId == attributeId && b.IsVariantOption, ct))
                        throw new ConflictException("Không đổi được kiểu dữ liệu: thuộc tính đang là trục biến thể trong bộ thuộc tính.",
                            new { attributeId, from = attr.DataType, to = dataType }, "ATTRIBUTE_IS_VARIANT_AXIS");
                }
            }
            if (dataType == AttributeDataTypes.Number && (dto.MinValue.HasValue || dto.MaxValue.HasValue))
            {
                var outOfRange = await _db.ProductSpecValues.AsNoTracking()
                    .CountAsync(v => v.AttributeId == attributeId && v.NumberValue != null
                                     && ((dto.MinValue != null && v.NumberValue < dto.MinValue) || (dto.MaxValue != null && v.NumberValue > dto.MaxValue)), ct);
                if (outOfRange > 0)
                    throw new ConflictException($"Có {outOfRange} thông số sản phẩm nằm ngoài khoảng mới — sửa thông số trước.",
                        new { attributeId, outOfRange }, "ATTRIBUTE_RANGE_CONFLICT");
            }

            var old = AttributeSnapshot(attr);
            attr.Name = name;
            attr.Slug = slug;
            attr.DataType = dataType;
            attr.Unit = unit;
            attr.Description = description;
            attr.MinValue = dto.MinValue;
            attr.MaxValue = dto.MaxValue;
            if (dto.IsActive.HasValue) attr.IsActive = dto.IsActive.Value;
            _audit.Add(AuditAttribute, attributeId.ToString(), "UPDATE", old, AttributeSnapshot(attr), Actor(actorUserId));
            await SaveAsync(ct);
            return await GetAttributeDtoAsync(attributeId, ct);
        }

        public async Task<bool> DeleteAttributeAsync(int actorUserId, int attributeId, CancellationToken ct = default)
        {
            var attr = await _db.ProductAttributes.Include(a => a.ProductAttributeValues).FirstOrDefaultAsync(a => a.Id == attributeId, ct);
            if (attr == null) return false;
            var bindings = await _db.CategoryAttributes.AsNoTracking().CountAsync(b => b.AttributeId == attributeId, ct);
            var specs = await _db.ProductSpecValues.AsNoTracking().CountAsync(v => v.AttributeId == attributeId, ct);
            var variants = await _db.ProductVariants.AsNoTracking().CountAsync(v => v.AttributeValue.Any(av => av.AttributeId == attributeId), ct);
            if (bindings + specs + variants > 0)
                throw new ConflictException("Thuộc tính đang được dùng (bộ thuộc tính / thông số / biến thể) — ngừng hoạt động thay vì xóa.",
                    new { attributeId, bindings, specs, variants }, "ATTRIBUTE_IN_USE");

            _audit.Add(AuditAttribute, attributeId.ToString(), "DELETE",
                new { attribute = AttributeSnapshot(attr), values = attr.ProductAttributeValues.Select(v => new { v.Id, v.Value, v.Slug }).ToList() },
                null, Actor(actorUserId));
            _db.ProductAttributeValues.RemoveRange(attr.ProductAttributeValues);
            _db.ProductAttributes.Remove(attr);
            await SaveAsync(ct);
            return true;
        }

        /// <summary>Slug duy nhất trong thuộc tính: slug gửi lên trùng → 409; slug tự sinh trùng → thêm hậu tố -2, -3...</summary>
        private async Task<string> ResolveValueSlugAsync(int attributeId, int? excludeValueId, string? requestedSlug, string value, CancellationToken ct)
        {
            var taken = (await _db.ProductAttributeValues.AsNoTracking()
                    .Where(v => v.AttributeId == attributeId && v.Slug != null && (excludeValueId == null || v.Id != excludeValueId))
                    .Select(v => v.Slug!)
                    .ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(requestedSlug))
            {
                var slug = Slugify(requestedSlug);
                if (slug.Length == 0 || slug.Length > 120)
                    throw new ValidationException("Slug giá trị không hợp lệ (chữ thường a-z, số, gạch ngang; tối đa 120 ký tự).",
                        new { slug = requestedSlug }, code: "INVALID_ATTRIBUTE_VALUE");
                if (taken.Contains(slug))
                    throw new ConflictException($"Slug \"{slug}\" đã tồn tại trong thuộc tính.", new { attributeId, slug }, "ATTRIBUTE_VALUE_SLUG_EXISTS");
                return slug;
            }

            var baseSlug = Truncate(Slugify(value), 110);
            if (baseSlug.Length == 0) baseSlug = "gia-tri";
            var candidate = baseSlug;
            for (var i = 2; taken.Contains(candidate); i++) candidate = $"{baseSlug}-{i}";
            return candidate;
        }

        public async Task<ProductAttributeValueDto> AddAttributeValueAsync(int actorUserId, int attributeId, CreateAttributeValueDto dto, CancellationToken ct = default)
        {
            if (dto == null) throw new ValidationException("Thiếu dữ liệu giá trị.", code: "INVALID_ATTRIBUTE_VALUE");
            var attr = await _db.ProductAttributes.AsNoTracking().FirstOrDefaultAsync(a => a.Id == attributeId, ct)
                       ?? throw new NotFoundException($"Không tìm thấy thuộc tính #{attributeId}.", new { attributeId }, "ATTRIBUTE_NOT_FOUND");
            if (!AttributeDataTypes.UsesValueList(attr.DataType))
                throw new BusinessRuleException("AttributeHasNoValueList",
                    $"Thuộc tính \"{attr.Slug}\" kiểu {attr.DataType} không có danh sách giá trị (chỉ Option/MultiOption).",
                    new { attributeId, attr.DataType }, "ATTRIBUTE_NOT_LIST_TYPE");
            var value = (dto.Value ?? "").Trim();
            if (value.Length == 0 || value.Length > 100)
                throw new ValidationException("Giá trị là bắt buộc, tối đa 100 ký tự.", code: "INVALID_ATTRIBUTE_VALUE");
            if (await _db.ProductAttributeValues.AsNoTracking().AnyAsync(v => v.AttributeId == attributeId && v.Value == value, ct))
                throw new ConflictException($"Giá trị \"{value}\" đã có trong thuộc tính \"{attr.Slug}\".", new { attributeId, value }, "ATTRIBUTE_VALUE_EXISTS");
            var slug = await ResolveValueSlugAsync(attributeId, null, dto.Slug, value, ct);

            var entity = new ProductAttributeValue { AttributeId = attributeId, Value = value, Slug = slug, DisplayOrder = dto.DisplayOrder };
            _db.ProductAttributeValues.Add(entity);
            await SaveAsync(ct);
            _audit.Add(AuditAttributeValue, entity.Id.ToString(), "CREATE", null,
                new { attribute = attr.Slug, entity.Value, entity.Slug, entity.DisplayOrder }, Actor(actorUserId));
            await SaveAsync(ct);
            return ToValueDto(entity, attr);
        }

        public async Task<ProductAttributeValueDto> UpdateAttributeValueAsync(int actorUserId, int valueId, UpdateAttributeValueDto dto, CancellationToken ct = default)
        {
            if (dto == null) throw new ValidationException("Thiếu dữ liệu giá trị.", code: "INVALID_ATTRIBUTE_VALUE");
            var entity = await _db.ProductAttributeValues.Include(v => v.Attribute).FirstOrDefaultAsync(v => v.Id == valueId, ct)
                         ?? throw new NotFoundException($"Không tìm thấy giá trị #{valueId}.", new { valueId }, "ATTRIBUTE_VALUE_NOT_FOUND");
            var old = new { entity.Value, entity.Slug, entity.DisplayOrder };

            var value = dto.Value == null ? entity.Value : dto.Value.Trim();
            if (value.Length == 0 || value.Length > 100)
                throw new ValidationException("Giá trị là bắt buộc, tối đa 100 ký tự.", code: "INVALID_ATTRIBUTE_VALUE");
            if (!string.Equals(value, entity.Value, StringComparison.Ordinal)
                && await _db.ProductAttributeValues.AsNoTracking().AnyAsync(v => v.AttributeId == entity.AttributeId && v.Value == value && v.Id != valueId, ct))
                throw new ConflictException($"Giá trị \"{value}\" đã có trong thuộc tính.", new { entity.AttributeId, value }, "ATTRIBUTE_VALUE_EXISTS");

            string? slug = entity.Slug;
            if (dto.Slug != null)
                slug = await ResolveValueSlugAsync(entity.AttributeId, valueId, dto.Slug, value, ct); // "" → sinh lại từ Value
            else if (slug == null)
                slug = await ResolveValueSlugAsync(entity.AttributeId, valueId, null, value, ct);    // dữ liệu cũ chưa có slug

            entity.Value = value;
            entity.Slug = slug;
            if (dto.DisplayOrder.HasValue) entity.DisplayOrder = dto.DisplayOrder.Value;
            _audit.Add(AuditAttributeValue, valueId.ToString(), "UPDATE", old,
                new { entity.Value, entity.Slug, entity.DisplayOrder }, Actor(actorUserId));
            await SaveAsync(ct);
            return ToValueDto(entity, entity.Attribute);
        }

        public async Task<bool> DeleteAttributeValueAsync(int actorUserId, int valueId, CancellationToken ct = default)
        {
            var entity = await _db.ProductAttributeValues.Include(v => v.Attribute).FirstOrDefaultAsync(v => v.Id == valueId, ct);
            if (entity == null) return false;
            var specs = await _db.ProductSpecValues.AsNoTracking().CountAsync(v => v.AttributeValueId == valueId, ct);
            var variants = await _db.ProductVariants.AsNoTracking().CountAsync(v => v.AttributeValue.Any(av => av.Id == valueId), ct);
            if (specs + variants > 0)
                throw new ConflictException($"Giá trị \"{entity.Value}\" đang được dùng ({specs} thông số, {variants} biến thể) — không xóa được.",
                    new { valueId, specs, variants }, "ATTRIBUTE_VALUE_IN_USE");
            _audit.Add(AuditAttributeValue, valueId.ToString(), "DELETE",
                new { attribute = entity.Attribute.Slug, entity.Value, entity.Slug }, null, Actor(actorUserId));
            _db.ProductAttributeValues.Remove(entity);
            await SaveAsync(ct);
            return true;
        }

        // ═══════════════════════════════════════════════════════════════ Biến thể

        public async Task<List<ProductVariantDto>> GetVariantsAsync(int productId, bool includeInternal, CancellationToken ct = default)
        {
            var q = _db.ProductVariants.AsNoTracking().Where(v => v.ProductId == productId);
            if (!includeInternal) q = q.Where(v => v.IsActive);
            var list = await q
                .OrderByDescending(v => v.IsDefault).ThenBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                .Select(v => new ProductVariantDto
                {
                    Id = v.Id,
                    ProductId = v.ProductId,
                    SKU = v.SKU,
                    Price = v.Price,
                    CompareAtPrice = v.CompareAtPrice,
                    CostPrice = includeInternal ? v.CostPrice : null,
                    StockQuantity = v.Inventories.Select(i => (int?)i.CurrentStock).FirstOrDefault() ?? v.StockQuantity,
                    Barcode = v.Barcode,
                    IsActive = v.IsActive,
                    CreatedAt = v.CreatedAt,
                    Name = v.Name,
                    ImageId = v.ImageId,
                    ImageUrl = v.Image != null ? (v.Image.ImageUrl ?? (v.Image.SysFile != null ? v.Image.SysFile.FileUrl : null)) : null,
                    IsDefault = v.IsDefault,
                    DisplayOrder = v.DisplayOrder,
                    UpdatedAt = v.UpdatedAt,
                    Attributes = v.AttributeValue.OrderBy(av => av.AttributeId).ThenBy(av => av.DisplayOrder)
                        .Select(av => new ProductAttributeValueDto
                        {
                            Id = av.Id, AttributeId = av.AttributeId, AttributeName = av.Attribute.Name, AttributeCode = av.Attribute.Slug,
                            Value = av.Value, Slug = av.Slug, DisplayOrder = av.DisplayOrder,
                        }).ToList(),
                })
                .AsSplitQuery()
                .ToListAsync(ct);
            return list;
        }

        private sealed record PreparedVariant(
            int Index, string Sku, decimal Price, decimal? Compare, decimal? Cost, int Stock, string? Barcode, string? Name,
            int? ImageId, bool IsDefault, bool IsActive, int DisplayOrder, List<int> ValueIds);

        private static object VariantSnapshot(ProductVariant v) => new
        {
            v.Id, v.ProductId, sku = v.SKU, v.Name, v.Price, v.CompareAtPrice, v.CostPrice, v.Barcode, v.ImageId,
            v.IsDefault, v.IsActive, v.DisplayOrder, v.StockQuantity,
            attributeValueIds = v.AttributeValue.Select(a => a.Id).OrderBy(x => x).ToList(),
        };

        private static string ComboKey(IEnumerable<int> ids) => string.Join(",", ids.Distinct().OrderBy(x => x));

        private async Task ValidateImagesAsync(int productId, IEnumerable<int> imageIds, Dictionary<string, List<string>> errors, string key, CancellationToken ct)
        {
            var ids = imageIds.Distinct().ToList();
            if (ids.Count == 0) return;
            var owned = await _db.ProductImages.AsNoTracking().Where(i => ids.Contains(i.Id) && i.ProductId == productId)
                .Select(i => i.Id).ToListAsync(ct);
            foreach (var bad in ids.Except(owned))
                AddError(errors, key, $"Ảnh #{bad} không phải ảnh của sản phẩm #{productId}.");
        }

        /// <summary>Giá trị phải tồn tại, thuộc thuộc tính Option/MultiOption, mỗi thuộc tính tối đa một giá trị cho một biến thể.</summary>
        private static void ValidateOptionSet(IReadOnlyList<int> ids, IReadOnlyDictionary<int, ProductAttributeValue> values,
            Dictionary<string, List<string>> errors, string key)
        {
            var perAttribute = new HashSet<int>();
            foreach (var id in ids)
            {
                if (!values.TryGetValue(id, out var v)) { AddError(errors, key, $"Giá trị thuộc tính #{id} không tồn tại."); continue; }
                if (!AttributeDataTypes.UsesValueList(v.Attribute.DataType))
                    AddError(errors, key, $"Thuộc tính \"{v.Attribute.Slug}\" kiểu {v.Attribute.DataType} không làm lựa chọn biến thể được.");
                if (!perAttribute.Add(v.AttributeId))
                    AddError(errors, key, $"Biến thể chỉ có một giá trị cho thuộc tính \"{v.Attribute.Slug}\".");
            }
        }

        private async Task<Dictionary<int, ProductAttributeValue>> LoadValuesAsync(IEnumerable<int> ids, CancellationToken ct)
        {
            var list = ids.Distinct().ToList();
            if (list.Count == 0) return new Dictionary<int, ProductAttributeValue>();
            return await _db.ProductAttributeValues.Include(v => v.Attribute).Where(v => list.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        }

        public async Task<List<ProductVariantDto>> CreateVariantsAsync(int actorUserId, int productId, IReadOnlyList<CreateVariantDto> variants,
            bool clearExisting, CancellationToken ct = default)
        {
            variants ??= Array.Empty<CreateVariantDto>();
            if (variants.Count == 0 && !clearExisting)
                throw new ValidationException("Danh sách biến thể trống.", code: "INVALID_VARIANT");
            if (variants.Count > MaxVariantsPerRequest)
                throw new ValidationException($"Tối đa {MaxVariantsPerRequest} biến thể mỗi lần.", code: "INVALID_VARIANT");
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct)
                          ?? throw new NotFoundException($"Không tìm thấy sản phẩm #{productId}.", new { productId }, "PRODUCT_NOT_FOUND");

            // ── Kiểm tra dữ liệu gửi lên ──
            var errors = new Dictionary<string, List<string>>();
            var prepared = new List<PreparedVariant>();
            for (var i = 0; i < variants.Count; i++)
            {
                var v = variants[i];
                var key = $"variants[{i}]";
                if (v == null) { AddError(errors, key, "Thiếu dữ liệu biến thể."); continue; }
                var sku = (v.SKU ?? "").Trim();
                if (sku.Length == 0) AddError(errors, key, "SKU là bắt buộc.");
                else if (sku.Length > 100) AddError(errors, key, "SKU tối đa 100 ký tự.");
                var compare = v.CompareAtPrice is > 0 ? v.CompareAtPrice : null;
                ValidatePrices(errors, key, v.Price, compare, v.CostPrice);
                if (v.StockQuantity < 0) AddError(errors, key, "Tồn đầu kỳ không được âm.");
                var barcode = Clean(v.Barcode);
                if (barcode is { Length: > 80 }) AddError(errors, key, "Barcode tối đa 80 ký tự.");
                var name = Clean(v.Name);
                if (name is { Length: > 200 }) AddError(errors, key, "Tên biến thể tối đa 200 ký tự.");
                if (v.IsDefault && !v.IsActive) AddError(errors, key, "Biến thể mặc định phải đang bán.");
                prepared.Add(new PreparedVariant(i, sku, v.Price, compare, v.CostPrice, v.StockQuantity, barcode, name,
                    v.ImageId is > 0 ? v.ImageId : null, v.IsDefault, v.IsActive, v.DisplayOrder,
                    (v.AttributeValueIds ?? new List<int>()).Distinct().ToList()));
            }
            if (prepared.Count(p => p.IsDefault) > 1) AddError(errors, "variants", "Chỉ một biến thể được đặt mặc định.");
            ThrowIfErrors(errors, "Dữ liệu biến thể không hợp lệ.", "INVALID_VARIANT");

            var dupSku = prepared.GroupBy(p => p.Sku, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (dupSku != null)
                throw new ConflictException($"SKU \"{dupSku.Key}\" bị lặp trong danh sách.", new { sku = dupSku.Key }, "SKU_EXISTS");
            var dupBarcode = prepared.Where(p => p.Barcode != null).GroupBy(p => p.Barcode!, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(g => g.Count() > 1);
            if (dupBarcode != null)
                throw new ConflictException($"Barcode \"{dupBarcode.Key}\" bị lặp trong danh sách.", new { barcode = dupBarcode.Key }, "BARCODE_EXISTS");

            foreach (var p in prepared.Where(p => p.ImageId != null))
                await ValidateImagesAsync(productId, new[] { p.ImageId!.Value }, errors, $"variants[{p.Index}]", ct);
            var valueMap = await LoadValuesAsync(prepared.SelectMany(p => p.ValueIds), ct);
            foreach (var p in prepared) ValidateOptionSet(p.ValueIds, valueMap, errors, $"variants[{p.Index}]");
            ThrowIfErrors(errors, "Dữ liệu biến thể không hợp lệ.", "INVALID_VARIANT");

            var actorName = await StockLedger.ActorNameAsync(_db, actorUserId, ct);
            var oldPrice = product.Price;
            var oldDiscount = product.Discount;

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            if (clearExisting)
            {
                var existing = await _db.ProductVariants.Include(v => v.AttributeValue).Where(v => v.ProductId == productId).ToListAsync(ct);
                foreach (var e in existing) await RemoveOrDeactivateAsync(e, actorUserId, ct);
                await SaveAsync(ct);
            }

            // ── Trùng với dữ liệu đã có ──
            var skus = prepared.Select(p => p.Sku).ToList();
            var takenSku = await _db.ProductVariants.AsNoTracking().Where(v => skus.Contains(v.SKU)).Select(v => v.SKU).FirstOrDefaultAsync(ct);
            if (takenSku != null)
                throw new ConflictException($"SKU \"{takenSku}\" đã tồn tại.", new { sku = takenSku }, "SKU_EXISTS");
            var barcodes = prepared.Where(p => p.Barcode != null).Select(p => p.Barcode!).ToList();
            if (barcodes.Count > 0)
            {
                var takenBarcode = await _db.ProductVariants.AsNoTracking().Where(v => v.Barcode != null && barcodes.Contains(v.Barcode))
                    .Select(v => v.Barcode).FirstOrDefaultAsync(ct);
                if (takenBarcode != null)
                    throw new ConflictException($"Barcode \"{takenBarcode}\" đã tồn tại.", new { barcode = takenBarcode }, "BARCODE_EXISTS");
            }
            var existingCombos = (await _db.ProductVariants.AsNoTracking().Where(v => v.ProductId == productId && v.IsActive)
                    .Select(v => new { v.SKU, Ids = v.AttributeValue.Select(a => a.Id).ToList() })
                    .ToListAsync(ct))
                .Where(x => x.Ids.Count > 0)
                .ToDictionary(x => ComboKey(x.Ids), x => x.SKU);
            foreach (var p in prepared.Where(p => p.IsActive && p.ValueIds.Count > 0))
            {
                var combo = ComboKey(p.ValueIds);
                if (existingCombos.TryGetValue(combo, out var otherSku))
                    throw new ConflictException($"Tổ hợp thuộc tính của \"{p.Sku}\" trùng với biến thể \"{otherSku}\".",
                        new { sku = p.Sku, conflictsWith = otherSku }, "VARIANT_COMBINATION_EXISTS");
                existingCombos[combo] = p.Sku;
            }

            if (prepared.Any(p => p.IsDefault)) await ClearDefaultsAsync(productId, null, ct);

            // ── Chèn biến thể (tồn = 0, tồn đầu kỳ ghi qua sổ kho bên dưới) ──
            var now = DateTime.UtcNow;
            var created = new List<(ProductVariant Entity, PreparedVariant Input)>();
            foreach (var p in prepared)
            {
                var entity = new ProductVariant
                {
                    ProductId = productId,
                    SKU = p.Sku,
                    Price = p.Price,
                    CompareAtPrice = p.Compare,
                    CostPrice = p.Cost,
                    StockQuantity = 0,
                    Barcode = p.Barcode,
                    IsActive = true, // default DB = 1: đặt false sau khi chèn
                    Name = p.Name,
                    ImageId = p.ImageId,
                    IsDefault = p.IsDefault,
                    DisplayOrder = p.DisplayOrder,
                    CreatedAt = now,
                    UpdatedAt = now,
                    AttributeValue = p.ValueIds.Select(id => valueMap[id]).ToList(),
                };
                _db.ProductVariants.Add(entity);
                created.Add((entity, p));
            }
            await SaveAsync(ct);
            if (created.Any(c => !c.Input.IsActive))
            {
                foreach (var c in created.Where(c => !c.Input.IsActive)) c.Entity.IsActive = false;
                await SaveAsync(ct);
            }

            // ── Dòng tồn kho của từng biến thể + lịch sử tồn đầu kỳ ──
            foreach (var (entity, input) in created)
            {
                var inv = await StockLedger.GetOrCreateAsync(_db, productId, ct, entity.Id);
                if (input.Stock > 0)
                    StockLedger.Apply(_db, inv, input.Stock, InventoryTransactionType.Adjustment, input.Cost ?? 0m, StockLedger.RefManual, null,
                        $"Tồn đầu kỳ khi tạo biến thể {entity.SKU}", actorName, now, updateAverageCost: input.Cost is > 0);
            }
            await SaveAsync(ct);

            await NormalizeDefaultAsync(productId, null, ct);
            await SyncStockMirrorAsync(product, ct);
            if (await SyncPriceMirrorAsync(product, ct))
                LogPriceChange(product, oldPrice, oldDiscount, null, actorUserId, "variant-create");
            foreach (var (entity, input) in created)
                _audit.Add(AuditVariant, entity.Id.ToString(), "CREATE", null,
                    new { variant = VariantSnapshot(entity), openingStock = input.Stock }, Actor(actorUserId));
            await SaveAsync(ct);
            await tx.CommitAsync(ct);

            _logger.LogInformation("{Count} variants created for product {ProductId} by user {User} (clearExisting={Clear})",
                created.Count, productId, actorUserId, clearExisting);
            var ids = created.Select(c => c.Entity.Id).ToHashSet();
            return (await GetVariantsAsync(productId, true, ct)).Where(d => ids.Contains(d.Id)).ToList();
        }

        private static void ValidatePrices(Dictionary<string, List<string>> errors, string key, decimal price, decimal? compare, decimal? cost)
        {
            if (price < 0 || !HasMaxDecimals(price, 2)) AddError(errors, key, "Giá bán phải ≥ 0, tối đa 2 chữ số thập phân.");
            else if (compare is decimal c && (c < price || !HasMaxDecimals(c, 2)))
                AddError(errors, key, "Giá niêm yết (compareAtPrice) phải ≥ giá bán, tối đa 2 chữ số thập phân.");
            if (cost is < 0) AddError(errors, key, "Giá vốn không được âm.");
        }

        public async Task<ProductVariantDto?> UpdateVariantAsync(int actorUserId, int variantId, UpdateVariantDto dto, CancellationToken ct = default)
        {
            if (dto == null) throw new ValidationException("Thiếu dữ liệu biến thể.", code: "INVALID_VARIANT");
            var actorName = await StockLedger.ActorNameAsync(_db, actorUserId, ct);

            var productId = await StockLedger.WithConcurrencyRetryAsync(_db, async () =>
            {
                var v = await _db.ProductVariants.Include(x => x.AttributeValue).FirstOrDefaultAsync(x => x.Id == variantId, ct);
                if (v == null) return (int?)null;
                var product = await _db.Products.FirstAsync(p => p.Id == v.ProductId, ct);
                var old = VariantSnapshot(v);

                // ── Kiểm tra ──
                var errors = new Dictionary<string, List<string>>();
                const string key = "variant";
                string? sku = null;
                if (dto.SKU != null)
                {
                    sku = dto.SKU.Trim();
                    if (sku.Length == 0) AddError(errors, "sku", "SKU không được rỗng.");
                    else if (sku.Length > 100) AddError(errors, "sku", "SKU tối đa 100 ký tự.");
                }
                var newPrice = dto.Price ?? v.Price;
                var newCompare = dto.CompareAtPrice.HasValue ? (dto.CompareAtPrice > 0 ? dto.CompareAtPrice : null) : v.CompareAtPrice;
                ValidatePrices(errors, key, newPrice, newCompare, dto.CostPrice);
                string? barcode = null;
                if (dto.Barcode != null)
                {
                    barcode = Clean(dto.Barcode);
                    if (barcode is { Length: > 80 }) AddError(errors, "barcode", "Barcode tối đa 80 ký tự.");
                }
                string? name = null;
                if (dto.Name != null)
                {
                    name = Clean(dto.Name);
                    if (name is { Length: > 200 }) AddError(errors, "name", "Tên biến thể tối đa 200 ký tự.");
                }
                int? imageId = null;
                if (dto.ImageId is > 0)
                {
                    imageId = dto.ImageId;
                    await ValidateImagesAsync(v.ProductId, new[] { dto.ImageId.Value }, errors, "imageId", ct);
                }
                if (dto.StockQuantity is < 0) AddError(errors, "stockQuantity", "Tồn kho không được âm.");
                var newActive = dto.IsActive ?? v.IsActive;
                if (dto.IsDefault == true && !newActive) AddError(errors, "isDefault", "Biến thể mặc định phải đang bán.");
                Dictionary<int, ProductAttributeValue>? valueMap = null;
                List<int>? newValueIds = null;
                if (dto.AttributeValueIds != null)
                {
                    newValueIds = dto.AttributeValueIds.Distinct().ToList();
                    valueMap = await LoadValuesAsync(newValueIds, ct);
                    ValidateOptionSet(newValueIds, valueMap, errors, "attributeValueIds");
                }
                ThrowIfErrors(errors, "Dữ liệu biến thể không hợp lệ.", "INVALID_VARIANT");

                if (sku != null && !string.Equals(sku, v.SKU, StringComparison.OrdinalIgnoreCase)
                    && await _db.ProductVariants.AsNoTracking().AnyAsync(x => x.SKU == sku && x.Id != variantId, ct))
                    throw new ConflictException($"SKU \"{sku}\" đã tồn tại.", new { sku }, "SKU_EXISTS");
                if (barcode != null && !string.Equals(barcode, v.Barcode, StringComparison.OrdinalIgnoreCase)
                    && await _db.ProductVariants.AsNoTracking().AnyAsync(x => x.Barcode == barcode && x.Id != variantId, ct))
                    throw new ConflictException($"Barcode \"{barcode}\" đã tồn tại.", new { barcode }, "BARCODE_EXISTS");
                if (newActive && (newValueIds ?? v.AttributeValue.Select(a => a.Id).ToList()) is { Count: > 0 } comboIds)
                {
                    var combo = ComboKey(comboIds);
                    var others = await _db.ProductVariants.AsNoTracking()
                        .Where(x => x.ProductId == v.ProductId && x.IsActive && x.Id != variantId)
                        .Select(x => new { x.SKU, Ids = x.AttributeValue.Select(a => a.Id).ToList() })
                        .ToListAsync(ct);
                    var clash = others.FirstOrDefault(o => o.Ids.Count > 0 && ComboKey(o.Ids) == combo);
                    if (clash != null)
                        throw new ConflictException($"Tổ hợp thuộc tính trùng với biến thể \"{clash.SKU}\".",
                            new { variantId, conflictsWith = clash.SKU }, "VARIANT_COMBINATION_EXISTS");
                }

                var oldPrice = product.Price;
                var oldDiscount = product.Discount;
                var oldVariantPrice = v.Price;
                var oldVariantCompare = v.CompareAtPrice;
                var now = DateTime.UtcNow;

                await using var tx = await _db.Database.BeginTransactionAsync(ct);

                // ── Áp thay đổi ──
                if (sku != null) v.SKU = sku;
                v.Price = newPrice;
                v.CompareAtPrice = newCompare;
                if (dto.CostPrice.HasValue) v.CostPrice = dto.CostPrice;
                if (dto.Barcode != null) v.Barcode = barcode;
                if (dto.Name != null) v.Name = name;
                if (dto.ImageId.HasValue) v.ImageId = imageId;
                if (dto.DisplayOrder.HasValue) v.DisplayOrder = dto.DisplayOrder.Value;
                v.IsActive = newActive;
                if (newValueIds != null)
                {
                    v.AttributeValue.Clear();
                    foreach (var id in newValueIds) v.AttributeValue.Add(valueMap![id]);
                }
                int? avoidDefault = null;
                if (!newActive) v.IsDefault = false;
                if (dto.IsDefault == false && v.IsDefault)
                {
                    v.IsDefault = false;
                    avoidDefault = v.Id;
                }
                v.UpdatedAt = now;
                if (dto.IsDefault == true && !v.IsDefault)
                {
                    await ClearDefaultsAsync(v.ProductId, v.Id, ct); // lưu luôn các thay đổi ở trên
                    v.IsDefault = true;
                }

                // ── Tồn: chỉ qua sổ kho ──
                if (dto.StockQuantity is int target)
                {
                    var inv = await StockLedger.GetOrCreateAsync(_db, v.ProductId, ct, v.Id);
                    var before = inv.CurrentStock;
                    if (target != before)
                    {
                        if (!await _permissions.HasAnyPermissionAsync(actorUserId, new[] { Permissions.InventoryAdjust }, ct))
                            throw new ForbiddenException(
                                $"Đổi tồn kho cần quyền {Permissions.InventoryAdjust} — dùng POST /api/v1/inventory/products/{v.ProductId}/adjust với variantId.",
                                new { variantId, currentStock = before, requested = target }, "INVENTORY_ADJUST_REQUIRED");
                        StockLedger.Apply(_db, inv, target - before, InventoryTransactionType.Adjustment, inv.AverageCost, StockLedger.RefManual, null,
                            $"Sửa tồn từ màn biến thể {v.SKU}: {before} → {target}", actorName, now);
                        _audit.Add("Inventory", v.ProductId.ToString(), "ADJUST",
                            oldValues: new { stock = before, variantId = v.Id, sku = v.SKU },
                            newValues: new { stock = target, delta = target - before, reason = InventoryTransactionType.Adjustment.ToString(), source = "variant-update" },
                            userId: Actor(actorUserId));
                    }
                }

                await SaveAsync(ct);
                await NormalizeDefaultAsync(v.ProductId, avoidDefault, ct);
                await SyncStockMirrorAsync(product, ct);
                var mirrorChanged = await SyncPriceMirrorAsync(product, ct);
                var variantPriceChanged = oldVariantPrice != v.Price || oldVariantCompare != v.CompareAtPrice;
                if (mirrorChanged || variantPriceChanged)
                    LogPriceChange(product, oldPrice, oldDiscount,
                        variantPriceChanged
                            ? new List<object> { new { id = v.Id, sku = v.SKU, oldPrice = oldVariantPrice, newPrice = v.Price, oldCompareAtPrice = oldVariantCompare, newCompareAtPrice = v.CompareAtPrice } }
                            : null,
                        actorUserId, "variant-update");
                _audit.Add(AuditVariant, v.Id.ToString(), "UPDATE", old, VariantSnapshot(v), Actor(actorUserId));
                await SaveAsync(ct);
                await tx.CommitAsync(ct);
                return (int?)v.ProductId;
            });

            if (productId == null) return null;
            return (await GetVariantsAsync(productId.Value, true, ct)).FirstOrDefault(x => x.Id == variantId);
        }

        public async Task<VariantDeleteResultDto?> DeleteVariantAsync(int actorUserId, int variantId, CancellationToken ct = default)
        {
            var v = await _db.ProductVariants.Include(x => x.AttributeValue).FirstOrDefaultAsync(x => x.Id == variantId, ct);
            if (v == null) return null;
            var product = await _db.Products.FirstAsync(p => p.Id == v.ProductId, ct);
            var oldPrice = product.Price;
            var oldDiscount = product.Discount;

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var result = await RemoveOrDeactivateAsync(v, actorUserId, ct);
            await SaveAsync(ct);
            await NormalizeDefaultAsync(product.Id, null, ct);
            await SyncStockMirrorAsync(product, ct);
            if (await SyncPriceMirrorAsync(product, ct))
                LogPriceChange(product, oldPrice, oldDiscount, null, actorUserId, result.Deleted ? "variant-delete" : "variant-deactivate");
            await SaveAsync(ct);
            await tx.CommitAsync(ct);
            _logger.LogInformation("Variant {VariantId} of product {ProductId}: {Outcome} by user {User}",
                variantId, product.Id, result.Deleted ? "deleted" : "deactivated", actorUserId);
            return result;
        }

        /// <summary>
        /// Xóa hẳn biến thể (kèm dòng tồn 0 và lịch sử 0) nếu chưa phát sinh giao dịch; ngược lại ngừng bán.
        /// Không gọi SaveChanges. Cần Include(AttributeValue) để xóa dòng map.
        /// </summary>
        private async Task<VariantDeleteResultDto> RemoveOrDeactivateAsync(ProductVariant v, int actorUserId, CancellationToken ct)
        {
            var reasons = new List<string>();
            if (await _db.OrderItems.AsNoTracking().AnyAsync(o => o.VariantId == v.Id, ct))
                reasons.Add("đã có trong đơn hàng");
            if (await _db.ShoppingCartItems.AsNoTracking().AnyAsync(c => c.VariantId == v.Id, ct))
                reasons.Add("đang nằm trong giỏ hàng");
            var inventories = await _db.Inventories.Where(i => i.VariantId == v.Id).ToListAsync(ct);
            var invIds = inventories.Select(i => i.Id).ToList();
            if (inventories.Any(i => i.CurrentStock != 0))
                reasons.Add("còn tồn kho");
            if (invIds.Count > 0 && await _db.InventoryHistories.AsNoTracking().AnyAsync(h => invIds.Contains(h.InventoryId) && h.Quantity != 0, ct))
                reasons.Add("đã có lịch sử xuất nhập kho");
            if (invIds.Count > 0 && await _db.StocktakeItems.AsNoTracking().AnyAsync(s => invIds.Contains(s.InventoryId), ct))
                reasons.Add("nằm trong phiếu kiểm kho");

            var snapshot = VariantSnapshot(v);
            if (reasons.Count > 0)
            {
                v.IsActive = false;
                v.IsDefault = false;
                v.UpdatedAt = DateTime.UtcNow;
                _audit.Add(AuditVariant, v.Id.ToString(), "DEACTIVATE", snapshot, new { isActive = false, isDefault = false, reasons }, Actor(actorUserId));
                return new VariantDeleteResultDto
                {
                    VariantId = v.Id,
                    Deleted = false,
                    Deactivated = true,
                    Reasons = reasons,
                    Message = $"Biến thể {v.SKU} {string.Join(", ", reasons)} nên không xóa được — đã chuyển sang ngừng bán (IsActive = false).",
                };
            }

            if (invIds.Count > 0)
                _db.InventoryHistories.RemoveRange(await _db.InventoryHistories.Where(h => invIds.Contains(h.InventoryId)).ToListAsync(ct));
            _db.Inventories.RemoveRange(inventories);
            v.AttributeValue.Clear();
            _db.ProductVariants.Remove(v);
            _audit.Add(AuditVariant, v.Id.ToString(), "DELETE", snapshot, null, Actor(actorUserId));
            return new VariantDeleteResultDto
            {
                VariantId = v.Id,
                Deleted = true,
                Deactivated = false,
                Message = $"Đã xóa biến thể {v.SKU}.",
            };
        }

        /// <summary>Bỏ cờ mặc định của các biến thể khác rồi lưu (tránh vi phạm UX_ProductVariants_Product_Default khi đổi mặc định).</summary>
        private async Task ClearDefaultsAsync(int productId, int? exceptVariantId, CancellationToken ct)
        {
            var defaults = await _db.ProductVariants
                .Where(v => v.ProductId == productId && v.IsDefault && (exceptVariantId == null || v.Id != exceptVariantId))
                .ToListAsync(ct);
            foreach (var d in defaults)
            {
                d.IsDefault = false;
                d.UpdatedAt = DateTime.UtcNow;
            }
            await SaveAsync(ct);
        }

        /// <summary>
        /// Bất biến: sản phẩm có biến thể đang bán thì có đúng một biến thể mặc định đang bán.
        /// Thiếu → chọn biến thể đang bán đầu tiên theo DisplayOrder, Id (tránh avoidVariantId nếu còn lựa chọn khác).
        /// </summary>
        private async Task NormalizeDefaultAsync(int productId, int? avoidVariantId, CancellationToken ct)
        {
            var variants = await _db.ProductVariants.Where(v => v.ProductId == productId).ToListAsync(ct);
            var changed = false;
            foreach (var v in variants.Where(v => v.IsDefault && !v.IsActive))
            {
                v.IsDefault = false;
                changed = true;
            }
            var activeDefaults = variants.Where(v => v.IsDefault && v.IsActive).OrderBy(v => v.DisplayOrder).ThenBy(v => v.Id).ToList();
            foreach (var extra in activeDefaults.Skip(1))
            {
                extra.IsDefault = false;
                changed = true;
            }
            if (changed) await SaveAsync(ct);
            if (activeDefaults.Count > 0) return;

            var candidate = variants.Where(v => v.IsActive)
                .OrderBy(v => v.Id == avoidVariantId ? 1 : 0).ThenBy(v => v.DisplayOrder).ThenBy(v => v.Id)
                .FirstOrDefault();
            if (candidate == null) return;
            candidate.IsDefault = true;
            candidate.UpdatedAt = DateTime.UtcNow;
            await SaveAsync(ct);
        }

        // ═══════════════════════════════════════════════════════════════ Tiện ích

        private async Task<int> LaptopGroupIdAsync(CancellationToken ct) =>
            await _db.ProductGroups.AsNoTracking().Where(g => g.Code == ProductGroupCodes.Laptop).Select(g => g.Id).FirstOrDefaultAsync(ct);

        private static int? Actor(int actorUserId) => actorUserId > 0 ? actorUserId : null;

        private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max].TrimEnd('-');

        private static bool HasMaxDecimals(decimal value, int decimals) => decimal.Round(value, decimals) == value;

        private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
        {
            if (!errors.TryGetValue(key, out var list)) errors[key] = list = new List<string>();
            list.Add(message);
        }

        private static void ThrowIfErrors(Dictionary<string, List<string>> errors, string message, string code)
        {
            if (errors.Count == 0) return;
            var first = errors.First();
            throw new ValidationException($"{message} {first.Key}: {first.Value[0]}",
                errors: errors.ToDictionary(e => e.Key, e => e.Value.ToArray()), code: code);
        }

        /// <summary>Slug ASCII: bỏ dấu tiếng Việt (đ → d), chữ thường, ký tự khác chữ/số → "-". "Không dây 2.4GHz" → "khong-day-2-4ghz".</summary>
        internal static string Slugify(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var s = text.Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(s.Length);
            var dash = false;
            foreach (var ch in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                var c = char.ToLowerInvariant(ch);
                if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
                {
                    sb.Append(c);
                    dash = false;
                }
                else if (sb.Length > 0 && !dash)
                {
                    sb.Append('-');
                    dash = true;
                }
            }
            return sb.ToString().Trim('-');
        }

        /// <summary>SaveChanges + đổi lỗi unique/check/FK của SQL Server thành 409/400 có thông báo rõ.</summary>
        private async Task SaveAsync(CancellationToken ct)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql)
            {
                var (index, message) = DescribeUnique(sql.Message);
                throw new ConflictException(message, new { constraint = index }, "UNIQUE_CONFLICT");
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 } sql)
            {
                if (sql.Message.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase))
                    throw new ValidationException("Dữ liệu vi phạm ràng buộc (giá ≥ 0, giá niêm yết ≥ giá bán, tồn kho không âm...).",
                        new { detail = sql.Message }, code: "CHECK_CONSTRAINT");
                throw new ConflictException("Dữ liệu đang được tham chiếu ở nơi khác.", new { detail = sql.Message }, "REFERENCE_CONFLICT");
            }
        }

        private static readonly (string Index, string Message)[] UniqueMessages =
        {
            ("UX_ProductVariants_SKU", "SKU đã tồn tại."),
            ("UX_ProductVariants_Barcode", "Barcode đã tồn tại."),
            ("UX_ProductVariants_Product_Default", "Sản phẩm đã có biến thể mặc định khác (thao tác đồng thời) — vui lòng thử lại."),
            ("UX_PAV_Attribute_Slug", "Slug giá trị đã tồn tại trong thuộc tính."),
            ("UX_PAV_Attribute_Value", "Giá trị đã tồn tại trong thuộc tính."),
            ("UX_ProductAttributes_Slug", "Mã thuộc tính đã tồn tại."),
            ("UX_ProductGroups_Code", "Mã nhóm đã tồn tại."),
            ("UX_CategoryAttributes_Group_Category_Attribute", "Thuộc tính bị lặp trong bộ thuộc tính."),
            ("UX_ProductSpecValues", "Thông số bị lặp."),
            ("UX_Inventories", "Dòng tồn kho của đơn vị bán đã tồn tại."),
        };

        private static (string? Index, string Message) DescribeUnique(string sqlMessage)
        {
            foreach (var (index, message) in UniqueMessages)
                if (sqlMessage.Contains(index, StringComparison.OrdinalIgnoreCase))
                    return (index, message);
            return (null, "Dữ liệu bị trùng với bản ghi đã có.");
        }
    }

    /// <summary>Cây danh mục rút gọn để tính nhóm hiệu lực (giống CatalogService.GroupOf: GroupId của chính nó hoặc tổ tiên gần nhất, không có → laptop).</summary>
    internal static class CatalogTree
    {
        internal sealed record CatRow(int Id, int? ParentId, int? GroupId, bool IsDeleted, string Name);

        public static async Task<Dictionary<int, CatRow>> LoadAsync(ApplicationDbContext db, CancellationToken ct) =>
            await db.Categories.IgnoreQueryFilters().AsNoTracking()
                .Select(c => new CatRow(c.Id, c.ParentId, c.GroupId, c.IsDeleted, c.Name))
                .ToDictionaryAsync(c => c.Id, ct);

        public static int GroupOf(IReadOnlyDictionary<int, CatRow> cats, int? categoryId, int laptopGroupId)
        {
            var guard = 0;
            while (categoryId is int id && cats.TryGetValue(id, out var c) && guard++ < 50)
            {
                if (c.GroupId is int g) return g;
                categoryId = c.ParentId;
            }
            return laptopGroupId;
        }

        /// <summary>Tổ tiên → chính nó (gốc trước).</summary>
        public static List<int> Ancestry(IReadOnlyDictionary<int, CatRow> cats, int? categoryId)
        {
            var chain = new List<int>();
            var guard = 0;
            while (categoryId is int id && cats.TryGetValue(id, out var c) && guard++ < 50 && !chain.Contains(id))
            {
                chain.Insert(0, id);
                categoryId = c.ParentId;
            }
            return chain;
        }

        /// <summary>Mọi con cháu (không gồm chính nó).</summary>
        public static List<int> Descendants(IReadOnlyDictionary<int, CatRow> cats, int categoryId)
        {
            var result = new List<int>();
            var queue = new Queue<int>();
            queue.Enqueue(categoryId);
            while (queue.Count > 0 && result.Count < 5000)
            {
                var current = queue.Dequeue();
                foreach (var child in cats.Values.Where(c => c.ParentId == current && c.Id != categoryId && !result.Contains(c.Id)))
                {
                    result.Add(child.Id);
                    queue.Enqueue(child.Id);
                }
            }
            return result;
        }
    }

    /// <summary>Quy tắc nhóm của danh mục — xem ICategoryGroupPolicy.</summary>
    public sealed class CategoryGroupPolicy : ICategoryGroupPolicy
    {
        private readonly ApplicationDbContext _db;

        public CategoryGroupPolicy(ApplicationDbContext db) => _db = db;

        public async Task<CategoryPlacementResult> ResolveAsync(CategoryPlacementRequest request, CancellationToken ct = default)
        {
            var cats = await CatalogTree.LoadAsync(_db, ct);
            var groups = await _db.ProductGroups.AsNoTracking().Select(g => new { g.Id, g.Code }).ToListAsync(ct);
            var laptopId = groups.FirstOrDefault(g => g.Code == ProductGroupCodes.Laptop)?.Id ?? 0;
            string CodeOf(int id) => groups.FirstOrDefault(g => g.Id == id)?.Code ?? $"#{id}";

            if (request.RequestedGroupId is int requested && groups.All(g => g.Id != requested))
                throw new ValidationException($"Nhóm hàng #{requested} không tồn tại.", new { groupId = requested }, code: "GROUP_NOT_FOUND");

            if (request.ParentId is int parentId)
            {
                if (!cats.TryGetValue(parentId, out var parent) || parent.IsDeleted)
                    throw new ValidationException($"Danh mục cha #{parentId} không tồn tại.", new { parentId }, code: "PARENT_NOT_FOUND");
                if (request.CategoryId is int self && (parentId == self || CatalogTree.Ancestry(cats, parentId).Contains(self)))
                    throw new BusinessRuleException("CategoryCycle",
                        "Không thể đặt danh mục làm con của chính nó hoặc của danh mục con của nó.",
                        new { categoryId = self, parentId }, "CATEGORY_CYCLE");
            }

            int? previous = request.CategoryId is int cid && cats.ContainsKey(cid) ? CatalogTree.GroupOf(cats, cid, laptopId) : null;

            // Sửa mà không đổi nhóm, không đổi cha: giữ nguyên (kể cả dữ liệu cũ chưa đồng bộ)
            if (request.CategoryId != null && request.RequestedGroupId == null && !request.ParentChanged)
                return new CategoryPlacementResult { GroupId = request.CurrentGroupId, PreviousEffectiveGroupId = previous, GroupChanged = false };

            var target = request.RequestedGroupId
                         ?? (request.CategoryId == null
                             ? (request.ParentId is int p1 ? CatalogTree.GroupOf(cats, p1, laptopId) : laptopId)
                             : previous ?? laptopId);

            if (request.ParentId is int p2)
            {
                var parentGroup = CatalogTree.GroupOf(cats, p2, laptopId);
                if (parentGroup != target)
                    throw new BusinessRuleException("CategoryGroupMismatch",
                        $"Danh mục con phải cùng nhóm với danh mục cha (cha thuộc nhóm {CodeOf(parentGroup)}, yêu cầu nhóm {CodeOf(target)}).",
                        new { parentId = p2, parentGroupId = parentGroup, groupId = target }, "CATEGORY_GROUP_MISMATCH");
            }

            return new CategoryPlacementResult
            {
                GroupId = target > 0 ? target : null,
                PreviousEffectiveGroupId = previous,
                GroupChanged = previous != null && previous != target,
            };
        }

        public async Task<int> CascadeGroupAsync(int categoryId, int groupId, CancellationToken ct = default)
        {
            var cats = await CatalogTree.LoadAsync(_db, ct);
            var descendants = CatalogTree.Descendants(cats, categoryId);
            var now = DateTime.UtcNow;
            var count = 0;
            if (descendants.Count > 0)
            {
                var children = await _db.Categories.IgnoreQueryFilters()
                    .Where(c => descendants.Contains(c.Id) && c.GroupId != null && c.GroupId != groupId)
                    .ToListAsync(ct);
                foreach (var c in children)
                {
                    c.GroupId = groupId;
                    c.UpdatedAt = now;
                    count++;
                }
            }
            var scope = descendants.Append(categoryId).ToList();
            var bindings = await _db.CategoryAttributes
                .Where(b => b.CategoryId != null && scope.Contains(b.CategoryId.Value) && b.GroupId != groupId)
                .ToListAsync(ct);
            foreach (var b in bindings)
            {
                b.GroupId = groupId;
                count++;
            }
            return count;
        }
    }
}
