namespace FashionStore.Middleware;

/// <summary>Saytın xətası olmayan halları xəta emalına çatmamış bağlayır, error logunda yalnız əsl nasazlıqlar qalır.</summary>
public class RequestGuardMiddleware
{
    private const int ClientClosedRequest = 499; // nginx-in kodu: müştəri cavabı gözləmədi

    private readonly RequestDelegate _next;

    public RequestGuardMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception) when (context.RequestAborted.IsCancellationRequested && IsCancellation(exception))
        {
            if (!context.Response.HasStarted) context.Response.StatusCode = ClientClosedRequest;
        }
    }

    private static bool IsCancellation(Exception exception) => exception is OperationCanceledException || exception.InnerException is OperationCanceledException;
}
