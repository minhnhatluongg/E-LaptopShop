using E_LaptopShop.Application.DTOs;

namespace E_LaptopShop.Application.Services.Interfaces
{
    /// <summary>Một đơn vị bán đã xác thực: sản phẩm không biến thể, hoặc đúng một biến thể đang bán.</summary>
    public sealed record SellableUnit(
        int ProductId,
        int? VariantId,
        string ProductName,
        string? VariantName,
        string? Sku,
        decimal ListPrice,
        decimal FinalPrice,
        int Available,
        string? ImageUrl,
        string GroupCode);

    /// <summary>Kết quả xác thực một dòng (productId, variantId?) — Unit hoặc lý do không bán được.</summary>
    public sealed record SellableResolution(SellableUnit? Unit, string? Error, bool NotFound = false);

    /// <summary>Xác định đơn vị bán và giá/tồn hiện tại ở server (giỏ, đặt hàng, batch).</summary>
    public interface ISellableUnitResolver
    {
        /// <summary>Ném NotFoundException (404) hoặc BusinessRuleException (422) khi không bán được.</summary>
        Task<SellableUnit> ResolveAsync(int productId, int? variantId, CancellationToken ct = default);

        Task<IReadOnlyDictionary<(int ProductId, int? VariantId), SellableResolution>> TryResolveManyAsync(
            IEnumerable<(int ProductId, int? VariantId)> keys, CancellationToken ct = default);
    }

    public sealed class OrderPlacementLine
    {
        public int ProductId { get; init; }
        public int? VariantId { get; init; }
        public int Quantity { get; init; }
    }

    public sealed class OrderPlacementRequest
    {
        /// <summary>Null: khách chưa đăng nhập.</summary>
        public int? UserId { get; init; }
        /// <summary>Lấy dòng từ giỏ của UserId (bỏ qua Lines).</summary>
        public bool FromCart { get; init; }
        public IReadOnlyList<OrderPlacementLine> Lines { get; init; } = Array.Empty<OrderPlacementLine>();
        public int? ShippingAddressId { get; init; }
        public string PaymentMethod { get; init; } = "COD";
        public string? ShippingMethod { get; init; }
        public string? DiscountCode { get; init; }
        /// <summary>Ghi chú đã ghép sẵn (khách: GUEST_INFO=...).</summary>
        public string? Notes { get; init; }
        public string? IdempotencyKey { get; init; }
    }

    public sealed record OrderPlacementResult(int OrderId, bool Replayed);

    /// <summary>
    /// Đặt hàng nguyên tử: giá và tồn tính ở server, trừ kho có điều kiện trong một transaction,
    /// snapshot tên/SKU/biến thể/giá, chống tạo trùng bằng Idempotency-Key. Hoàn kho theo sổ kho của đơn.
    /// </summary>
    public interface IOrderPlacementService
    {
        Task<OrderPlacementResult> PlaceAsync(OrderPlacementRequest request, CancellationToken ct = default);

        /// <summary>
        /// Đổi trạng thái có điều kiện (UPDATE ... WHERE Status IN from), có thể nối thêm ghi chú trong cùng câu lệnh.
        /// True nếu lời gọi này thắng; chỉ bên thắng được hoàn kho/hoàn tiền.
        /// </summary>
        Task<bool> TryTransitionStatusAsync(int orderId, IReadOnlyCollection<string> fromStatuses, string toStatus,
            string? updatedBy, CancellationToken ct = default, string? appendNote = null);

        /// <summary>Hoàn phần tồn đơn còn đang giữ (net âm trong InventoryHistories của đơn). Gọi lại không hoàn thêm.</summary>
        Task<int> ReleaseOrderStockAsync(int orderId, string note, string actor, CancellationToken ct = default);

        /// <summary>
        /// Hủy đơn và hoàn kho trong một transaction. False nếu đơn không còn ở fromStatuses
        /// (đã bị hủy/chuyển trạng thái bởi yêu cầu khác) — khi đó không hoàn kho, không được hoàn tiền.
        /// </summary>
        Task<bool> CancelAndReleaseAsync(int orderId, IReadOnlyCollection<string> fromStatuses, string actor,
            string? appendNote, string releaseNote, string? cancelReason = null, CancellationToken ct = default);
    }

    public sealed class CartLineInput
    {
        public int ProductId { get; set; }
        public int? VariantId { get; set; }
        public int Quantity { get; set; } = 1;
    }

    public sealed class CartMergeResultDto
    {
        public ShoppingCartDto Cart { get; set; } = new();
        /// <summary>Dòng không gộp được hoặc bị giảm số lượng, kèm lý do.</summary>
        public List<CartMergeIssueDto> Issues { get; set; } = new();
    }

    public sealed class CartMergeIssueDto
    {
        public int ProductId { get; set; }
        public int? VariantId { get; set; }
        public int RequestedQuantity { get; set; }
        public int AcceptedQuantity { get; set; }
        public string Reason { get; set; } = "";
    }

    /// <summary>Giỏ hàng theo đơn vị bán: thêm, gộp giỏ khách, làm mới giá/khả dụng khi đọc.</summary>
    public interface ICartService
    {
        Task<ShoppingCartItemDto> AddAsync(int userId, int productId, int? variantId, int quantity, CancellationToken ct = default);
        /// <summary>Đặt số lượng một dòng (≤ 0 thì xóa, trả null). Kiểm tra tồn và làm mới giá.</summary>
        Task<ShoppingCartItemDto?> SetQuantityAsync(int userId, int itemId, int quantity, CancellationToken ct = default);
        Task<CartMergeResultDto> MergeAsync(int userId, IEnumerable<CartLineInput> lines, CancellationToken ct = default);
        /// <summary>Gắn giá hiện tại, biến thể, khả dụng vào DTO giỏ (và lưu lại đơn giá đã đổi).</summary>
        Task EnrichAsync(ShoppingCartDto cart, CancellationToken ct = default);
    }
}
