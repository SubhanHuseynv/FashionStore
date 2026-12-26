using System.Net;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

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
            foreach (var network in trusted) options.KnownIPNetworks.Add(network);
        });
    }

    /// <summary>
    /// Host başlığını göndərən yazır, https və giriş yönləndirmələri isə ondan qurulur. Ona görə yalnız Site:BaseUrl-un domeni (www ilə və onsuz)
    /// və lokal ünvanlar qəbul olunur. Başqa domenlər lazımdırsa, "AllowedHosts" (nöqtəli vergüllə) yazılır.
    /// </summary>
    public static IServiceCollection AddStoreHosts(this IServiceCollection services)
    {
        services.AddOptions<HostFilteringOptions>().PostConfigure<IConfiguration>((options, configuration) =>
        {
            if (!string.IsNullOrWhiteSpace(configuration["AllowedHosts"]) || !Uri.TryCreate(configuration["Site:BaseUrl"], UriKind.Absolute, out var site)) return;
            var name = site.Host.StartsWith("www.") ? site.Host[4..] : site.Host;
            options.AllowedHosts = new[] { name, "www." + name, "localhost", "127.0.0.1", "[::1]" };
        });
        return services;
    }

    private static IPNetwork Parse(string text)
    {
        var parts = text.Split('/');
        if (parts.Length <= 2 && IPAddress.TryParse(parts[0], out var address))
        {
            var bytes = address.GetAddressBytes();
            var bits = bytes.Length * 8;
            if (parts.Length == 1) return new IPNetwork(address, bits);
            if (int.TryParse(parts[1], out var prefix) && prefix > 0 && prefix <= bits)
            {
                // IPNetwork yalnız şəbəkənin öz ünvanını qəbul edir: 10.0.0.5/8 yazılıbsa, 10.0.0.0/8 olur
                for (var bit = prefix; bit < bits; bit++) bytes[bit / 8] &= (byte)~(0x80 >> bit % 8);
                return new IPNetwork(new IPAddress(bytes), prefix);
            }
        }
        throw new InvalidOperationException($"Proxy:Trusted düzgün deyil: \"{text}\". IP və ya şəbəkə yazın, məsələn 10.0.0.5 və ya 172.16.0.0/12.");
    }
}
