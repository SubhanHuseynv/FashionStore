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
    Cart,
    /// <summary>Göndərilmiş sifarişlər (RateLimit:OrdersPerHour): saxta sifariş axını stoku boşaltmasın.</summary>
    Order,
    /// <summary>Bir hesaba göndərilən şifrə bərpası məktubları (RateLimit:PasswordResetsPerHour).</summary>
    PasswordReset,
    /// <summary>Bir ünvana göndərilən qeydiyyat məktubları (RateLimit:RegistrationsPerHour).</summary>
    Registration,
    /// <summary>Axtarış və filterlər (RateLimit:SearchesPerMinute): hər biri bazaya bir neçə ağır sorğudur.</summary>
    Search
}

/// <summary>Bir IP ünvanından və ya bir hesab üçün müəyyən müddətdə qəbul olunan sorğuların sayı.</summary>
public sealed class AttemptLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<(AttemptKind Kind, string Key)> _limiter;

    public AttemptLimiter(IConfiguration configuration)
    {
        var (minute, hour) = (TimeSpan.FromMinutes(1), TimeSpan.FromHours(1));
        var limits = new Dictionary<AttemptKind, (int Count, TimeSpan Window)>
        {
            [AttemptKind.Form] = (configuration.GetValue("RateLimit:AccountFormsPerMinute", 10), minute),
            [AttemptKind.Cart] = (configuration.GetValue("RateLimit:CartChangesPerMinute", 120), minute),
            [AttemptKind.Order] = (configuration.GetValue("RateLimit:OrdersPerHour", 20), hour),
            [AttemptKind.PasswordReset] = (configuration.GetValue("RateLimit:PasswordResetsPerHour", 3), hour),
            [AttemptKind.Registration] = (configuration.GetValue("RateLimit:RegistrationsPerHour", 3), hour),
            [AttemptKind.Search] = (configuration.GetValue("RateLimit:SearchesPerMinute", 120), minute)
        };
        _limiter = PartitionedRateLimiter.Create<(AttemptKind Kind, string Key), (AttemptKind, string)>(key => RateLimitPartition.GetSlidingWindowLimiter(key, _ =>
            new SlidingWindowRateLimiterOptions { PermitLimit = limits[key.Kind].Count, Window = limits[key.Kind].Window, SegmentsPerWindow = 6, QueueLimit = 0 }));
    }

    public bool TryAcquire(AttemptKind kind, IPAddress? address) => TryAcquire(kind, Key(address));

    public bool TryAcquire(AttemptKind kind, string key)
    {
        using var lease = _limiter.AttemptAcquire((kind, key));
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

    /// <summary>Verilibsə, yalnız bu sorğu parametrlərindən biri olanda sayılır.</summary>
    public string[] WhenQuery { get; set; } = Array.Empty<string>();

    public LimitAttemptsAttribute(AttemptKind kind = AttemptKind.Form) => _kind = kind;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (WhenQuery.Length > 0 && !WhenQuery.Any(context.HttpContext.Request.Query.ContainsKey)) return;
        var limiter = context.HttpContext.RequestServices.GetRequiredService<AttemptLimiter>();
        if (!limiter.TryAcquire(_kind, context.HttpContext.Connection.RemoteIpAddress)) context.Result = new StatusCodeResult(StatusCodes.Status429TooManyRequests);
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
