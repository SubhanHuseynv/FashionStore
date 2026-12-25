using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FashionStore.Filters;

/// <summary>Bir IP ünvanından dəqiqədə göndərilən hesab formalarının sayı (RateLimit:AccountFormsPerMinute).</summary>
public sealed class AttemptLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public AttemptLimiter(IConfiguration configuration)
    {
        var limit = configuration.GetValue("RateLimit:AccountFormsPerMinute", 10);
        _limiter = PartitionedRateLimiter.Create<string, string>(key => RateLimitPartition.GetSlidingWindowLimiter(key, _ =>
            new SlidingWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 }));
    }

    public bool TryAcquire(string key)
    {
        using var lease = _limiter.AttemptAcquire(key);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class LimitAttemptsAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var limiter = context.HttpContext.RequestServices.GetRequiredService<AttemptLimiter>();
        if (!limiter.TryAcquire(context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"))
            context.Result = new StatusCodeResult(StatusCodes.Status429TooManyRequests);
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
