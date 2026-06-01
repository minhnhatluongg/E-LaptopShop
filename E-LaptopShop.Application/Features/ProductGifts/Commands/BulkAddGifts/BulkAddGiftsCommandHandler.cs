using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Features.ProductGifts.Commands.BulkAddGifts
{
    public class BulkAddGiftsCommandHandler
        : IRequestHandler<BulkAddGiftsCommand, BulkAddGiftsResult>
    {
        private readonly IProductGiftService _service;
        private readonly ILogger<BulkAddGiftsCommandHandler> _logger;

        public BulkAddGiftsCommandHandler(
            IProductGiftService service,
            ILogger<BulkAddGiftsCommandHandler> logger)
        {
            _service = service;
            _logger = logger;
        }

        public async Task<BulkAddGiftsResult> Handle(BulkAddGiftsCommand request, CancellationToken ct)
        {
            int created = 0, skipped = 0;
            var errors = new System.Collections.Generic.List<string>();

            foreach (var productId in request.ProductIds.Distinct())
            {
                foreach (var g in request.Gifts)
                {
                    if (productId == g.GiftProductId) { skipped++; continue; }
                    try
                    {
                        await _service.AddAsync(new AddProductGiftDto
                        {
                            ProductId     = productId,
                            GiftProductId = g.GiftProductId,
                            Quantity      = g.Quantity,
                            GiftPrice     = g.GiftPrice,
                            Note          = g.Note,
                            IsActive      = true,
                        }, request.CreatedBy, ct);
                        created++;
                    }
                    catch (System.InvalidOperationException ex)
                        when (ex.Message.Contains("đã được gán"))
                    {
                        skipped++;
                    }
                    catch (System.Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "[BulkAddGifts] Failed product={ProductId} gift={GiftId}",
                            productId, g.GiftProductId);
                        errors.Add($"P#{productId}/G#{g.GiftProductId}: {ex.Message}");
                    }
                }
            }

            return new BulkAddGiftsResult
            {
                Created = created,
                Skipped = skipped,
                Errors  = errors,
            };
        }
    }
}
