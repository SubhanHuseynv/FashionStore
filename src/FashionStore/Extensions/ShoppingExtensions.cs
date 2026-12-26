using FashionStore.Services.Orders;
using FashionStore.Services.Shopping;

namespace FashionStore.Extensions;

public static class ShoppingExtensions
{
    public static IServiceCollection AddStoreShopping(this IServiceCollection services, CookieSecurePolicy cookieSecurity)
    {
        services.AddHttpContextAccessor();
        services.AddScoped(provider => new ShopperIdentity(
            provider.GetRequiredService<IHttpContextAccessor>().HttpContext ?? throw new InvalidOperationException("Sorğu yoxdur."), cookieSecurity));
        services.AddScoped<CartService>();
        services.AddScoped<WishlistService>();
        services.AddScoped<GuestDataService>();
        services.AddScoped<OrderEmails>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<OrderStatusService>();
        services.AddScoped<OrderQueryService>();
        services.AddHostedService<GuestDataCleaner>();
        return services;
    }
}
