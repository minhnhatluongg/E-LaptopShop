using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.Common.Pagination;
using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>Quản lý tồn kho và kiểm kho (trang quản trị).</summary>
    public interface IInventoryAdminService
    {
        Task<PagedResult<InventoryListItemDto>> GetInventoryAsync(InventoryQueryParams query, CancellationToken ct = default);

        Task<InventorySummaryDto> GetSummaryAsync(CancellationToken ct = default);

        Task<PagedResult<InventoryMovementDto>> GetMovementsAsync(InventoryMovementQuery query, CancellationToken ct = default);

        /// <summary>Điều chỉnh tồn tay (hỏng, thất lạc, trả về...). Bắt buộc ghi chú lý do.</summary>
        Task<InventoryListItemDto> AdjustAsync(int actorUserId, int productId, AdjustStockRequest request, CancellationToken ct = default);

        Task<InventoryListItemDto> UpdateSettingsAsync(int actorUserId, int productId, UpdateInventorySettingsRequest request, CancellationToken ct = default);

        Task<List<ReorderSuggestionDto>> GetReorderSuggestionsAsync(int take, CancellationToken ct = default);

        // ── Kiểm kho ──
        Task<PagedResult<StocktakeListItemDto>> GetStocktakesAsync(string? status, int page, int pageSize, CancellationToken ct = default);

        Task<StocktakeDetailDto> GetStocktakeAsync(int id, CancellationToken ct = default);

        Task<StocktakeDetailDto> CreateStocktakeAsync(int actorUserId, CreateStocktakeRequest request, CancellationToken ct = default);

        Task<StocktakeDetailDto> SaveCountsAsync(int actorUserId, int id, SaveStocktakeCountsRequest request, CancellationToken ct = default);

        /// <summary>Gửi duyệt: mọi dòng phải có số đếm.</summary>
        Task<StocktakeDetailDto> SubmitStocktakeAsync(int actorUserId, int id, CancellationToken ct = default);

        /// <summary>Duyệt: áp chênh lệch (đếm − hệ thống) vào tồn hiện tại. Người duyệt không được là người đã đếm/gửi.</summary>
        Task<StocktakeDetailDto> ApproveStocktakeAsync(int actorUserId, int id, ReviewStocktakeRequest request, CancellationToken ct = default);

        /// <summary>Trả lại cho người kiểm đếm lại.</summary>
        Task<StocktakeDetailDto> RejectStocktakeAsync(int actorUserId, int id, ReviewStocktakeRequest request, CancellationToken ct = default);

        Task<StocktakeDetailDto> CancelStocktakeAsync(int actorUserId, int id, ReviewStocktakeRequest request, CancellationToken ct = default);
    }

    /// <summary>Nhà cung cấp và phiếu nhập hàng.</summary>
    public interface IPurchasingService
    {
        Task<List<SupplierDto>> GetSuppliersAsync(string? search, bool? active, CancellationToken ct = default);

        Task<SupplierDto> CreateSupplierAsync(UpsertSupplierRequest request, CancellationToken ct = default);

        Task<SupplierDto> UpdateSupplierAsync(int id, UpsertSupplierRequest request, CancellationToken ct = default);

        Task<PagedResult<PurchaseOrderListItemDto>> GetPurchaseOrdersAsync(PurchaseOrderQuery query, CancellationToken ct = default);

        Task<PurchaseOrderDetailDto> GetPurchaseOrderAsync(int id, CancellationToken ct = default);

        Task<PurchaseOrderDetailDto> CreatePurchaseOrderAsync(int actorUserId, UpsertPurchaseOrderRequest request, CancellationToken ct = default);

        /// <summary>Chỉ sửa được khi phiếu còn Pending (chưa nhận dòng nào).</summary>
        Task<PurchaseOrderDetailDto> UpdatePurchaseOrderAsync(int actorUserId, int id, UpsertPurchaseOrderRequest request, CancellationToken ct = default);

        /// <summary>Nhận hàng (một phần hoặc đủ): cộng tồn kho, cập nhật giá vốn bình quân, ghi lịch sử kho.</summary>
        Task<PurchaseOrderDetailDto> ReceiveAsync(int actorUserId, int id, ReceivePurchaseOrderRequest request, CancellationToken ct = default);

        /// <summary>Hủy (khi chưa nhận gì) hoặc đóng phiếu thiếu (khi đã nhận một phần).</summary>
        Task<PurchaseOrderDetailDto> CancelOrCloseAsync(int actorUserId, int id, string? reason, CancellationToken ct = default);
    }
}
