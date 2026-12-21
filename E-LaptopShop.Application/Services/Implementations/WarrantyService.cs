using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Services.Implementations
{
    public class WarrantyService : IWarrantyService
    {
        private readonly IWarrantyCertificateRepository _repo;
        private readonly IOrderRepository               _orderRepo;
        private readonly IOrderItemRepository           _itemRepo;
        private readonly ILogger<WarrantyService>       _logger;

        private const int DEFAULT_WARRANTY_MONTHS = 24;

        public WarrantyService(
            IWarrantyCertificateRepository repo,
            IOrderRepository orderRepo,
            IOrderItemRepository itemRepo,
            ILogger<WarrantyService> logger)
        {
            _repo      = repo;
            _orderRepo = orderRepo;
            _itemRepo  = itemRepo;
            _logger    = logger;
        }

        // ── Generate ──────────────────────────────────────────────────────────

        public async Task GenerateForOrderAsync(int orderId, CancellationToken ct = default)
        {
            var order = await _orderRepo.GetByIdAsync(orderId, ct);
            if (order == null)
            {
                _logger.LogWarning("[Warranty] Order {OrderId} not found", orderId);
                return;
            }

            var items = await _itemRepo.GetByOrderIdAsync(orderId, ct);

            foreach (var item in items)
            {
                // Idempotent guard
                if (await _repo.ExistsForOrderItemAsync(item.Id, ct))
                {
                    _logger.LogDebug("[Warranty] Certificate already exists for OrderItem {ItemId}", item.Id);
                    continue;
                }

                var startDate = order.OrderDate.Date;
                var endDate   = startDate.AddMonths(DEFAULT_WARRANTY_MONTHS);

                var cert = new WarrantyCertificate
                {
                    WarrantyCode   = GenerateWarrantyCode(),
                    OrderId        = orderId,
                    OrderItemId    = item.Id,
                    ProductId      = item.ProductId,
                    UserId         = order.UserId,
                    SerialNumber   = item.SerialNumber,
                    ProductName    = WarrantyProductName(item),
                    PurchaseDate   = order.OrderDate,
                    WarrantyMonths = DEFAULT_WARRANTY_MONTHS,
                    StartDate      = startDate,
                    EndDate        = endDate,
                    Status         = "Active",
                    CreatedAt      = DateTime.UtcNow,
                };

                await _repo.CreateAsync(cert, ct);

                _logger.LogInformation(
                    "[Warranty] Generated {Code} for OrderItem {ItemId} Product={ProductId} Serial={Serial}",
                    cert.WarrantyCode, item.Id, item.ProductId, item.SerialNumber ?? "(none)");
            }
        }

        // ── Lookup ────────────────────────────────────────────────────────────

        public async Task<WarrantyDto?> LookupAsync(string query, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;

            var q = query.Trim();

            WarrantyCertificate? cert = q.StartsWith("WR-", StringComparison.OrdinalIgnoreCase)
                ? await _repo.GetByCodeAsync(q, ct)
                : await _repo.GetBySerialNumberAsync(q, ct);

            return cert == null ? null : ToDto(cert);
        }

        public async Task<IEnumerable<WarrantyDto>> GetByUserIdAsync(int userId, CancellationToken ct = default)
        {
            var certs = await _repo.GetByUserIdAsync(userId, ct);
            return certs.Select(ToDto);
        }

        public async Task<IEnumerable<WarrantyDto>> GetByOrderIdAsync(int orderId, CancellationToken ct = default)
        {
            var certs = await _repo.GetByOrderIdAsync(orderId, ct);
            return certs.Select(ToDto);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        /// <summary>Tên trên phiếu bảo hành: snapshot lúc đặt (tên + phiên bản), fallback tên sản phẩm hiện tại.</summary>
        private static string WarrantyProductName(Domain.Entities.OrderItem item)
        {
            var name = !string.IsNullOrWhiteSpace(item.ProductName) ? item.ProductName!
                     : item.Product?.Name ?? $"Sản phẩm #{item.ProductId}";
            if (!string.IsNullOrWhiteSpace(item.VariantName)) name = $"{name} ({item.VariantName})";
            return name.Length > 255 ? name[..255] : name;
        }

        private static string GenerateWarrantyCode()
        {
            var year   = DateTime.UtcNow.Year;
            var random = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100_000, 999_999);
            return $"WR-{year}-{random:D6}";
        }

        private static WarrantyDto ToDto(WarrantyCertificate w)
        {
            var now          = DateTime.UtcNow;
            var isExpired    = w.EndDate < now || w.Status == "Expired";
            var remaining    = isExpired ? 0 : Math.Max(0, (int)(w.EndDate - now).TotalDays);
            var statusLabel  = w.Status switch
            {
                "Active"  => isExpired ? "Đã hết hạn" : $"Còn hạn ({remaining} ngày)",
                "Expired" => "Đã hết hạn",
                "Voided"  => "Đã vô hiệu",
                _         => w.Status,
            };

            return new WarrantyDto
            {
                Id             = w.Id,
                WarrantyCode   = w.WarrantyCode,
                ProductName    = w.ProductName,
                SerialNumber   = w.SerialNumber,
                OrderNumber    = w.Order?.OrderNumber ?? $"#{w.OrderId}",
                PurchaseDate   = w.PurchaseDate,
                StartDate      = w.StartDate,
                EndDate        = w.EndDate,
                WarrantyMonths = w.WarrantyMonths,
                Status         = w.Status,
                StatusLabel    = statusLabel,
                IsExpired      = isExpired,
                RemainingDays  = remaining,
            };
        }
    }
}
