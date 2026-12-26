using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FashionStore.Filters;

public enum AttemptKind
{
    /// <summary>Hesab, sifariş, əlaqə və rəy formaları (RateLimit:AccountFormsPerMinute).</summary>
    Form,
    /// <summary>Səbət və istək siyahısı (RateLimit:CartChangesPerMinute). Mobil operatorun bir IP-sini çox adam paylaşır, ona görə hədd genişdir.</summary>
    Cart
}

/// <summary>Bir IP ünvanından dəqiqədə göndərilən sorğuların sayı.</summary>
public sealed class AttemptLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<(AttemptKind Kind, string Address)> _limiter;

    public AttemptLimiter(IConfiguration configuration)
    {
        var forms = configuration.GetValue("RateLimit:AccountFormsPerMinute", 10);
        var cart = configuration.GetValue("RateLimit:CartChangesPerMinute", 120);
        _limiter = PartitionedRateLimiter.Create<(AttemptKind Kind, string Address), (AttemptKind, string)>(key => RateLimitPartition.GetSlidingWindowLimiter(key, _ =>
            new SlidingWindowRateLimiterOptions { PermitLimit = key.Kind == AttemptKind.Cart ? cart : forms, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 }));
    }

    public bool TryAcquire(AttemptKind kind, IPAddress? address)
    {
        using var lease = _limiter.AttemptAcquire((kind, Key(address)));
        return lease.IsAcquired;
    }

    /// <summary>IPv6-da bir müştəriyə bütöv /64 şəbəkə verilir: ünvanını dəyişməklə həddi keçə bilməsin.</summary>
    public static string Key(IPAddress? address)
    {
        if (address == null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6) return address.ToString();
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }

    public void Dispose() => _limiter.Dispose();
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class LimitAttemptsAttribute : Attribute, IResourceFilter
{
    private readonly AttemptKind _kind;

    public LimitAttemptsAttribute(AttemptKind kind = AttemptKind.Form) => _kind = kind;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var limiter = context.HttpContext.RequestServices.GetRequiredService<AttemptLimiter>();
        if (!limiter.TryAcquire(_kind, context.HttpContext.Connection.RemoteIpAddress)) context.Result = new StatusCodeResult(StatusCodes.Status429TooManyRequests);
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
