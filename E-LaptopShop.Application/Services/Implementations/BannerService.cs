using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;

namespace E_LaptopShop.Application.Services.Implementations
{
    public class BannerService : IBannerService
    {
        private readonly IBannerRepository _repo;
        private readonly IMapper _mapper;

        public BannerService(IBannerRepository repo, IMapper mapper)
        {
            _repo = repo;
            _mapper = mapper;
        }

        public async Task<IEnumerable<BannerDto>> GetActiveByPositionAsync(string position, CancellationToken ct = default)
            => _mapper.Map<IEnumerable<BannerDto>>(await _repo.GetActiveByPositionAsync(position, ct));

        public async Task<IEnumerable<BannerDto>> GetAllAsync(CancellationToken ct = default)
        {
            var all = await _repo.GetAllAsync(ct);
            return _mapper.Map<IEnumerable<BannerDto>>(all.OrderBy(b => b.DisplayOrder));
        }

        public async Task<BannerDto?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var b = await _repo.GetByIdAsync(id, ct);
            return b == null ? null : _mapper.Map<BannerDto>(b);
        }

        public async Task<BannerDto> CreateAsync(CreateBannerDto dto, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Banner>(dto);
            entity.CreatedAt = DateTime.UtcNow;
            var saved = await _repo.AddAsync(entity, ct);
            return _mapper.Map<BannerDto>(saved);
        }

        public async Task<BannerDto?> UpdateAsync(int id, UpdateBannerDto dto, CancellationToken ct = default)
        {
            var existing = await _repo.GetByIdAsync(id, ct);
            if (existing == null) return null;
            _mapper.Map(dto, existing);
            var saved = await _repo.UpdateAsync(existing, ct);
            return _mapper.Map<BannerDto>(saved);
        }

        public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
            => _repo.DeleteAsync(id, ct);

        public async Task<BannerDto?> SetOrderAsync(int id, int order, CancellationToken ct = default)
        {
            var banner = await _repo.GetByIdAsync(id, ct);
            if (banner == null) return null;
            banner.DisplayOrder = order;
            var saved = await _repo.UpdateAsync(banner, ct);
            return _mapper.Map<BannerDto>(saved);
        }
    }
}
