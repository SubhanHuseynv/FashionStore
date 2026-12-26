namespace FashionStore.Middleware;

/// <summary>
/// Monitorinq xidmətləri və bəzi botlar səhifəni HEAD ilə yoxlayır, controller-lər isə yalnız GET tanıyır və 405 verirdi.
/// Sorğu GET kimi icra olunur; cavabın gövdəsini HEAD-də server özü göndərmir.
/// </summary>
public class HeadRequestMiddleware
{
    private readonly RequestDelegate _next;

    public HeadRequestMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await _next(context);
            return;
        }
        context.Request.Method = HttpMethods.Get;
        try
        {
            await _next(context);
        }
        finally
        {
            context.Request.Method = HttpMethods.Head; // logda HEAD görünsün
        }
    }
}
