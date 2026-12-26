using FashionStore.Services.Settings;

namespace FashionStore.Extensions;

public static class SettingsExtensions
{
    public static IServiceCollection AddStoreSettings(this IServiceCollection services)
    {
        services.AddSingleton<StoreContext>();
        services.AddScoped<SettingsService>();
        services.AddScoped<DeliveryService>();
        services.AddScoped<AboutService>();
        return services;
    }
}
