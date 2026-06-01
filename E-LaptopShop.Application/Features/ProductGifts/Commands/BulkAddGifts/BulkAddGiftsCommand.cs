using System.Collections.Generic;
using MediatR;

namespace E_LaptopShop.Application.Features.ProductGifts.Commands.BulkAddGifts
{
    /// <summary>
    /// Gán đồng loạt N quà tặng cho M sản phẩm chính.
    /// Bỏ qua các cặp (productId, giftProductId) đã tồn tại để idempotent.
    /// </summary>
    public record BulkAddGiftsCommand : IRequest<BulkAddGiftsResult>
    {
        public List<int> ProductIds { get; init; } = new();
        public List<GiftItem> Gifts { get; init; } = new();
        public string? CreatedBy { get; init; }
    }

    public record GiftItem
    {
        public int GiftProductId { get; init; }
        public int Quantity { get; init; } = 1;
        public decimal GiftPrice { get; init; } = 0m;
        public string? Note { get; init; }
    }

    public record BulkAddGiftsResult
    {
        public int Created { get; init; }
        public int Skipped { get; init; }
        public List<string> Errors { get; init; } = new();
    }
}
