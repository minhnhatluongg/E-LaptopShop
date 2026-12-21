using System;
using System.Collections.Generic;

namespace E_LaptopShop.Application.DTOs
{
    // ───────────────────────────── Tồn kho ─────────────────────────────

    public class InventoryQueryParams
    {
        /// <summary>Tên sản phẩm, mã sản phẩm, SKU / tên biến thể, vị trí kho.</summary>
        public string? Search { get; set; }
        public int? ProductId { get; set; }
        public int? CategoryId { get; set; }
        public int? BrandId { get; set; }
        /// <summary>all | in | low | out | reorder</summary>
        public string? Status { get; set; }
        /// <summary>name | stock | value | updated | sold</summary>
        public string? SortBy { get; set; }
        public bool Desc { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class InventoryListItemDto
    {
        public int InventoryId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        /// <summary>Null: dòng tồn cấp sản phẩm (sản phẩm không biến thể). Có giá trị: dòng tồn của biến thể.</summary>
        public int? VariantId { get; set; }
        public string? Sku { get; set; }
        public string? VariantName { get; set; }
        public bool? VariantActive { get; set; }
        /// <summary>Sản phẩm có biến thể đang bán.</summary>
        public bool HasVariants { get; set; }
        /// <summary>
        /// Dòng này là đơn vị bán thật (dòng biến thể, hoặc dòng sản phẩm của sản phẩm không có biến thể đang bán).
        /// False: tồn cũ cấp sản phẩm của sản phẩm đã chuyển sang biến thể — không bán được, nên chuyển sang biến thể.
        /// </summary>
        public bool IsSellableUnit { get; set; } = true;
        public string? Slug { get; set; }
        public string? ImageUrl { get; set; }
        public string? CategoryName { get; set; }
        public string? BrandName { get; set; }
        public bool ProductActive { get; set; }
        /// <summary>Dòng sản phẩm: giá niêm yết sản phẩm. Dòng biến thể: giá bán của biến thể.</summary>
        public decimal Price { get; set; }
        public int CurrentStock { get; set; }
        public int MinimumStock { get; set; }
        public int ReorderPoint { get; set; }
        public decimal AverageCost { get; set; }
        public decimal LastPurchasePrice { get; set; }
        public decimal StockValue { get; set; }
        public string? Location { get; set; }
        /// <summary>InStock | LowStock | OutOfStock | Discontinued</summary>
        public string Status { get; set; } = "";
        /// <summary>Số đã bán 30 ngày gần nhất (từ lịch sử kho).</summary>
        public int Sold30Days { get; set; }
        /// <summary>Đang chờ nhận từ các phiếu nhập chưa hoàn tất.</summary>
        public int IncomingQuantity { get; set; }
        public DateTime LastUpdated { get; set; }
    }

    /// <summary>Tổng quan tồn kho — tính trên các đơn vị bán (bỏ dòng tồn cũ cấp sản phẩm của sản phẩm đã có biến thể).</summary>
    public class InventorySummaryDto
    {
        /// <summary>Số sản phẩm (không đếm trùng khi có nhiều biến thể).</summary>
        public int TotalProducts { get; set; }
        /// <summary>Số đơn vị bán (dòng tồn): sản phẩm không biến thể + từng biến thể đang bán.</summary>
        public int TotalSellableUnits { get; set; }
        /// <summary>Số dòng tồn của biến thể đang bán.</summary>
        public int TotalVariants { get; set; }
        /// <summary>TotalUnits/StockValue: mọi dòng trừ dòng cấp sản phẩm cũ của sản phẩm đã có biến thể;
        /// Low/OutOfStock/Reorder: chỉ đơn vị bán (sản phẩm không biến thể + biến thể đang bán).</summary>
        public int TotalUnits { get; set; }
        public decimal StockValue { get; set; }
        public int LowStockCount { get; set; }
        public int OutOfStockCount { get; set; }
        public int ReorderCount { get; set; }
        public int OpenPurchaseOrders { get; set; }
        public int IncomingUnits { get; set; }
        public int StocktakesInProgress { get; set; }
        public int StocktakesWaitingApproval { get; set; }
    }

    public class AdjustStockRequest
    {
        /// <summary>Biến thể cần điều chỉnh (phải thuộc sản phẩm). Bỏ trống: sản phẩm không biến thể, hoặc biến thể duy nhất / mặc định.</summary>
        public int? VariantId { get; set; }
        /// <summary>set = đặt số tồn mới; delta = cộng/trừ.</summary>
        public string Mode { get; set; } = "delta";
        public int Quantity { get; set; }
        /// <summary>Adjustment | Damaged | Return | Transfer | Expired</summary>
        public string Reason { get; set; } = "Adjustment";
        public string Note { get; set; } = "";
    }

    public class UpdateInventorySettingsRequest
    {
        /// <summary>Biến thể (phải thuộc sản phẩm). Bỏ trống: như AdjustStockRequest.VariantId.</summary>
        public int? VariantId { get; set; }
        public int MinimumStock { get; set; }
        public int ReorderPoint { get; set; }
        public string? Location { get; set; }
    }

    public class InventoryMovementDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int? VariantId { get; set; }
        public string? Sku { get; set; }
        public string? VariantName { get; set; }
        public string TransactionType { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public DateTime TransactionDate { get; set; }
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }
        /// <summary>Mã chứng từ hiển thị: số đơn hàng, số phiếu nhập, mã phiếu kiểm kho.</summary>
        public string? ReferenceCode { get; set; }
        public string? Notes { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class InventoryMovementQuery
    {
        public int? ProductId { get; set; }
        public int? VariantId { get; set; }
        public string? Type { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string? Search { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 30;
    }

    // ───────────────────────────── Kiểm kho ─────────────────────────────

    public class CreateStocktakeRequest
    {
        public string Title { get; set; } = "";
        public string? Notes { get; set; }
        public int? CategoryId { get; set; }
        public int? BrandId { get; set; }
        public string? Location { get; set; }
        /// <summary>Chỉ lấy sản phẩm sắp hết / hết hàng.</summary>
        public bool OnlyLowStock { get; set; }
        /// <summary>Chọn đích danh sản phẩm (bỏ qua các bộ lọc khác nếu có).</summary>
        public List<int>? ProductIds { get; set; }
    }

    public class StocktakeCountInput
    {
        public int ItemId { get; set; }
        public int? CountedQuantity { get; set; }
        public string? Note { get; set; }
    }

    public class SaveStocktakeCountsRequest
    {
        public List<StocktakeCountInput> Items { get; set; } = new();
    }

    public class ReviewStocktakeRequest
    {
        public string? Note { get; set; }
    }

    public class StocktakeListItemDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public string Title { get; set; } = "";
        public string Status { get; set; } = "";
        public string? Scope { get; set; }
        public int ItemCount { get; set; }
        public int CountedCount { get; set; }
        public int DiscrepancyCount { get; set; }
        public int DiscrepancyUnits { get; set; }
        public decimal DiscrepancyValue { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? SubmittedByName { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? ReviewedByName { get; set; }
        public DateTime? ReviewedAt { get; set; }
    }

    public class StocktakeItemDto
    {
        public int Id { get; set; }
        public int InventoryId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string? ImageUrl { get; set; }
        public string? Location { get; set; }
        public int SystemQuantity { get; set; }
        /// <summary>Tồn hiện tại (có thể khác SystemQuantity nếu có bán/nhập trong lúc đếm).</summary>
        public int CurrentStock { get; set; }
        public int? CountedQuantity { get; set; }
        public int? Difference { get; set; }
        public int? AdjustedQuantity { get; set; }
        public decimal UnitCost { get; set; }
        public string? Note { get; set; }
        public string? CountedByName { get; set; }
        public DateTime? CountedAt { get; set; }
    }

    public class StocktakeDetailDto : StocktakeListItemDto
    {
        public string? Notes { get; set; }
        public string? ReviewNote { get; set; }
        public List<StocktakeItemDto> Items { get; set; } = new();
    }

    // ───────────────────────────── Nhà cung cấp ─────────────────────────────

    public class SupplierDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? ContactName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? Website { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public int OrderCount { get; set; }
        public decimal TotalPurchased { get; set; }
        public DateTime? LastOrderDate { get; set; }
    }

    public class UpsertSupplierRequest
    {
        public string Name { get; set; } = "";
        public string? ContactName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? Website { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
    }

    // ───────────────────────────── Phiếu nhập hàng ─────────────────────────────

    public class PurchaseOrderQuery
    {
        public string? Search { get; set; }
        public int? SupplierId { get; set; }
        /// <summary>Pending | Partial | Received | Closed | Cancelled | open (= Pending + Partial)</summary>
        public string? Status { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class PurchaseOrderLineInput
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public string? Notes { get; set; }
    }

    public class UpsertPurchaseOrderRequest
    {
        public int SupplierId { get; set; }
        public DateTime? ExpectedDate { get; set; }
        public string? Notes { get; set; }
        public List<PurchaseOrderLineInput> Items { get; set; } = new();
    }

    public class ReceiveLineInput
    {
        public int ItemId { get; set; }
        public int Quantity { get; set; }
    }

    public class ReceivePurchaseOrderRequest
    {
        public List<ReceiveLineInput> Items { get; set; } = new();
        public string? Note { get; set; }
    }

    public class PurchaseOrderListItemDto
    {
        public int Id { get; set; }
        public string PurchaseNumber { get; set; } = "";
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = "";
        public DateTime OrderDate { get; set; }
        public DateTime? ExpectedDate { get; set; }
        public string Status { get; set; } = "";
        public decimal TotalAmount { get; set; }
        public int ItemCount { get; set; }
        public int TotalQuantity { get; set; }
        public int ReceivedQuantity { get; set; }
        public string? CreatedBy { get; set; }
        public string? Notes { get; set; }
    }

    public class PurchaseOrderItemDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string? ImageUrl { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public decimal TotalCost { get; set; }
        public int ReceivedQuantity { get; set; }
        public int RemainingQuantity { get; set; }
        public int CurrentStock { get; set; }
        public string? Notes { get; set; }
    }

    public class PurchaseReceiptLineDto
    {
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
    }

    public class PurchaseReceiptDto
    {
        public DateTime ReceivedAt { get; set; }
        public string? ReceivedBy { get; set; }
        public string? Note { get; set; }
        public int TotalQuantity { get; set; }
        public List<PurchaseReceiptLineDto> Lines { get; set; } = new();
    }

    public class PurchaseOrderDetailDto : PurchaseOrderListItemDto
    {
        public string? SupplierPhone { get; set; }
        public string? SupplierEmail { get; set; }
        public List<PurchaseOrderItemDto> Items { get; set; } = new();
        public List<PurchaseReceiptDto> Receipts { get; set; } = new();
    }

    /// <summary>Gợi ý nhập hàng: sản phẩm dưới điểm đặt hàng lại.</summary>
    public class ReorderSuggestionDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int? VariantId { get; set; }
        public string? Sku { get; set; }
        public string? VariantName { get; set; }
        public string? ImageUrl { get; set; }
        public int CurrentStock { get; set; }
        public int ReorderPoint { get; set; }
        public int IncomingQuantity { get; set; }
        public int Sold30Days { get; set; }
        public int SuggestedQuantity { get; set; }
        public decimal LastPurchasePrice { get; set; }
    }
}
