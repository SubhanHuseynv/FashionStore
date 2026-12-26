using FashionStore.Services.Catalog;
using FashionStore.Services.Images;
using FashionStore.Services.Marketing;
using Microsoft.Extensions.Options;

namespace FashionStore.Extensions;

public static class CatalogExtensions
{
    public static IServiceCollection AddStoreCatalog(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CloudinaryOptions>(configuration.GetSection("Cloudinary"));
        services.AddSingleton<IImageStorage>(provider =>
        {
            var useLocal = provider.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
                && !provider.GetRequiredService<IOptions<CloudinaryOptions>>().Value.IsConfigured;
            return useLocal ? ActivatorUtilities.CreateInstance<LocalImageStorage>(provider) : ActivatorUtilities.CreateInstance<CloudinaryImageStorage>(provider);
        });
        services.AddSingleton<ImageUploader>();
        services.AddScoped<CatalogService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<AttributeService>();
        services.AddScoped<ProductService>();
        services.AddScoped<ProductImageService>();
        services.AddScoped<StockService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<CampaignService>();
        services.AddScoped<BannerService>();
        return services;
    }
}
