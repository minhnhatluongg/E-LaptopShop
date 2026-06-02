using System;
using E_LaptopShop.Application.Models;
using E_LaptopShop.Application.Services.Interfaces;
using E_LaptopShop.Domain.Entities;
using E_LaptopShop.Domain.Repositories;
using E_LaptopShop.Infra.Common;
using E_LaptopShop.Infra.Repositories;
using E_LaptopShop.Infra.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Infra
{
    public static class ConfigureServices
    {
        public static IServiceCollection AddInfraServices(this IServiceCollection services, IConfiguration configuration)
        {
            // Add DbContext
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(
                    configuration.GetConnectionString("DefaultConnection"),
                    b => b.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

            // Alias DbContext → ApplicationDbContext (dùng bởi BulkJobProcessor qua IServiceScopeFactory)
            services.AddScoped<DbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

            // Register Repositories
            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<ICategoryRepository, CategoryRepository>();
            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IProductSpecificationRepository, ProductSpecificationRepository>();
            services.AddScoped<IProductImageRepository, ProductImageRepository>();
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserAuthRepository, UserAuthRepository>();
            services.AddScoped<IPasswordHasher, PasswordHasher>();
            services.AddScoped<ISysFileRepository, SysFileRepository>();
            services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();
            services.AddScoped<IShoppingCartItemRepository, ShoppingCartItemRepository>();
            services.AddScoped<IOrderRepository, OrderRepository>();
            services.AddScoped<IOrderItemRepository, OrderItemRepository>();
            services.AddScoped<IInventoryRepository, InventoryRepository>();
            services.AddScoped<IInventoryHistoryRepository, InventoryHistoryRepository>();
            services.AddScoped<IUserAddressRepository,UserAddressRepository>();
            services.AddScoped<IRoleLookup, RoleLookupRepository>();
            services.AddScoped<ISlugGenerator, SlugGenerator>();
            services.AddScoped<IBrandRepository, BrandRepository>();
            services.AddScoped<ICouponRepository, CouponRepository>();
            services.AddScoped<IUserWalletRepository, UserWalletRepository>();
            services.AddScoped<IWalletTransactionRepository, WalletTransactionRepository>();
            services.AddScoped<IBannerRepository, BannerRepository>();
            services.AddScoped<IProductVariantRepository, ProductVariantRepository>();
            services.AddScoped<IProductAttributeRepository, ProductAttributeRepository>();
            services.AddScoped<IProductCommentRepository, ProductCommentRepository>();
            services.AddScoped<IProductReviewRepository, ProductReviewRepository>();
            services.AddScoped<IWalletRedeemCodeRepository, WalletRedeemCodeRepository>();
            services.AddScoped<IProductGiftRepository, ProductGiftRepository>();
            services.AddScoped<E_LaptopShop.Application.Services.Interfaces.ILoyaltyService,
                                E_LaptopShop.Infra.Services.LoyaltyService>();

            // AI Vision (Claude) — HttpClient có timeout 30s
            services.AddHttpClient<E_LaptopShop.Application.Services.Interfaces.IAiVisionService,
                                    E_LaptopShop.Infra.Services.AiVisionService>(c =>
            {
                c.Timeout = TimeSpan.FromSeconds(30);
            });

            services.AddScoped<IOrderHistoryRepository, OrderHistoryRepository>();
            services.AddScoped<IReturnRequestRepository, ReturnRequestRepository>();
            services.AddScoped<IShowroomRepository, ShowroomRepository>();
            services.AddScoped<E_LaptopShop.Application.Services.Interfaces.IShowroomService,
                                E_LaptopShop.Application.Services.Implementations.ShowroomService>();
            services.AddScoped<IWarrantyCertificateRepository, WarrantyCertificateRepository>();
            services.AddScoped<E_LaptopShop.Application.Services.Interfaces.IWarrantyService,
                                E_LaptopShop.Application.Services.Implementations.WarrantyService>();

            // Gifts catalog
            services.AddScoped<IGiftRepository, GiftRepository>();
            services.AddScoped<E_LaptopShop.Application.Services.Interfaces.IGiftService,
                                E_LaptopShop.Application.Services.Implementations.GiftService>();

            // Email service (Resend)
            services.Configure<EmailSettings>(configuration.GetSection("EmailSettings"));
            services.AddHttpClient<IEmailService, ResendEmailService>();

            return services;
        }
    }
}
