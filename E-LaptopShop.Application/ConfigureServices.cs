using E_LaptopShop.Application.Common.Behaviors;
using E_LaptopShop.Application.Services;
using E_LaptopShop.Application.Services.Implementations;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Repositories;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace E_LaptopShop.Application
{
    public static class ConfigureServices
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            var assembly = Assembly.GetExecutingAssembly();

            // Add AutoMapper
            services.AddAutoMapper(assembly);

            // Add MediatR with behaviors
            services.AddMediatR(cfg => 
            {
                cfg.RegisterServicesFromAssembly(assembly);
            });

            // Add FluentValidation
            services.AddValidatorsFromAssembly(assembly);

            //Clock
            services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();

            // ✨ Add Pipeline Behaviors (thứ tự quan trọng!)
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

            // ✨ Add Service Layer
            services.AddScoped<IProductService, ProductService>();
            services.AddScoped<IProductImageService, ProductImageService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IBrandService, BrandService>();
            services.AddScoped<ICategoryService, CategoriesService>();
            services.AddScoped<ICouponService, CouponService>();
            services.AddScoped<IWalletService, WalletService>();
            services.AddScoped<IProductDetailService, ProductDetailService>();
            services.AddScoped<IProductGiftService, ProductGiftService>();
            services.AddScoped<IBannerService, BannerService>();
            services.AddScoped<IInventoryService, InventoryService>();

            return services;
        }
    }
}
