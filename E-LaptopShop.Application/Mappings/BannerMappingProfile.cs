using AutoMapper;
using E_LaptopShop.Application.DTOs;
using E_LaptopShop.Application.Features.Banners.Commands.CreateBanner;
using E_LaptopShop.Application.Features.Banners.Commands.UpdateBanner;
using E_LaptopShop.Domain.Entities;

namespace E_LaptopShop.Application.Mappings
{
    public class BannerMappingProfile : Profile
    {
        public BannerMappingProfile()
        {
            CreateMap<Banner, BannerDto>();
            CreateMap<CreateBannerDto, Banner>()
                .ForMember(d => d.CreatedAt, opt => opt.Ignore());
            CreateMap<UpdateBannerDto, Banner>()
                .ForAllMembers(opt => opt.Condition((src, dest, val) => val != null));

            // CQRS commands → DTO (handler dùng để gọi service)
            CreateMap<CreateBannerCommand, CreateBannerDto>();
            CreateMap<UpdateBannerCommand, UpdateBannerDto>()
                .ForAllMembers(opt => opt.Condition((src, dest, val) => val != null));
        }
    }
}
