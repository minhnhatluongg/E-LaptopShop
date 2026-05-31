using E_LaptopShop.Application.Common.Exceptions;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace E_LaptopShop.Application.Services.Implementations
{
    public class ShowroomService : IShowroomService
    {
        private readonly IShowroomRepository      _repo;
        private readonly ILogger<ShowroomService> _logger;

        public ShowroomService(IShowroomRepository repo, ILogger<ShowroomService> logger)
        {
            _repo   = repo;
            _logger = logger;
        }

        public async Task<IEnumerable<ShowroomDto>> GetAllActiveAsync(CancellationToken ct = default)
        {
            var list = await _repo.GetAllActiveAsync(ct);
            return list.Select(ToDto);
        }

        public async Task<IEnumerable<ShowroomDto>> GetAllAsync(CancellationToken ct = default)
        {
            var list = await _repo.GetAllAsync(ct);
            return list.Select(ToDto);
        }

        public async Task<ShowroomDto?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var entity = await _repo.GetByIdAsync(id, ct);
            return entity is null ? null : ToDto(entity);
        }

        public async Task<ShowroomDto> CreateAsync(UpsertShowroomDto dto, CancellationToken ct = default)
        {
            Validate(dto);

            var entity = new Showroom
            {
                Name         = dto.Name.Trim(),
                Address      = dto.Address.Trim(),
                Phone        = dto.Phone?.Trim(),
                Email        = dto.Email?.Trim(),
                OpeningHours = dto.OpeningHours?.Trim(),
                MapEmbedUrl  = dto.MapEmbedUrl?.Trim(),
                IsActive     = dto.IsActive,
                DisplayOrder = dto.DisplayOrder,
                Status       = dto.Status,
                CreatedAt    = DateTime.UtcNow,
            };

            var created = await _repo.CreateAsync(entity, ct);
            _logger.LogInformation("[Showroom] Created Id={Id} Name={Name}", created.Id, created.Name);
            return ToDto(created);
        }

        public async Task<ShowroomDto> UpdateAsync(int id, UpsertShowroomDto dto, CancellationToken ct = default)
        {
            Validate(dto);

            var entity = await _repo.GetByIdAsync(id, ct)
                ?? throw new KeyNotFoundException($"Showroom #{id} không tồn tại.");

            entity.Name         = dto.Name.Trim();
            entity.Address      = dto.Address.Trim();
            entity.Phone        = dto.Phone?.Trim();
            entity.Email        = dto.Email?.Trim();
            entity.OpeningHours = dto.OpeningHours?.Trim();
            entity.MapEmbedUrl  = dto.MapEmbedUrl?.Trim();
            entity.IsActive     = dto.IsActive;
            entity.DisplayOrder = dto.DisplayOrder;
            entity.Status       = dto.Status;

            var updated = await _repo.UpdateAsync(entity, ct);
            _logger.LogInformation("[Showroom] Updated Id={Id}", id);
            return ToDto(updated);
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            var entity = await _repo.GetByIdAsync(id, ct)
                ?? throw new KeyNotFoundException($"Showroom #{id} không tồn tại.");

            await _repo.DeleteAsync(entity.Id, ct);
            _logger.LogInformation("[Showroom] Deleted Id={Id}", id);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static void Validate(UpsertShowroomDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                Throw.BadRequest("Tên showroom không được để trống.");
            if (string.IsNullOrWhiteSpace(dto.Address))
                Throw.BadRequest("Địa chỉ không được để trống.");
        }

        private static ShowroomDto ToDto(Showroom s) => new()
        {
            Id           = s.Id,
            Name         = s.Name,
            Address      = s.Address,
            Phone        = s.Phone,
            Email        = s.Email,
            OpeningHours = s.OpeningHours,
            MapEmbedUrl  = s.MapEmbedUrl,
            IsActive     = s.IsActive,
            DisplayOrder = s.DisplayOrder,
            Status       = s.Status,
        };
    }
}
