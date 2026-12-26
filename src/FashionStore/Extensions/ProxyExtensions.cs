using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace FashionStore.Extensions;

public static class ProxyExtensions
{
    /// <summary>
    /// Proxy (nginx, CDN) arxasında müştərinin IP-si və https X-Forwarded-For və X-Forwarded-Proto başlıqlarından oxunur.
    /// Başlığı hər kəs göndərə bilər, ona görə yalnız eyni serverdəki və "Proxy:Trusted" siyahısındakı proxy-yə inanılır:
    /// vergüllə ayrılmış IP və ya şəbəkə (10.0.0.5, 172.16.0.0/12).
    /// </summary>
    public static IServiceCollection AddStoreProxy(this IServiceCollection services, IConfiguration configuration)
    {
        var trusted = (configuration["Proxy:Trusted"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Parse).ToList();
        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = null; // zəncir sağdan oxunur və ilk etibarsız ünvanda dayanır
            foreach (var network in trusted) options.KnownNetworks.Add(network);
        });
    }

    private static IPNetwork Parse(string text)
    {
        var parts = text.Split('/');
        if (parts.Length <= 2 && IPAddress.TryParse(parts[0], out var address))
        {
            var bits = address.GetAddressBytes().Length * 8;
            if (parts.Length == 1) return new IPNetwork(address, bits);
            if (int.TryParse(parts[1], out var prefix) && prefix > 0 && prefix <= bits) return new IPNetwork(address, prefix);
        }
        throw new InvalidOperationException($"Proxy:Trusted düzgün deyil: \"{text}\". IP və ya şəbəkə yazın, məsələn 10.0.0.5 və ya 172.16.0.0/12.");
    }
}
