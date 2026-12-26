namespace FashionStore.Middleware;

public class SecurityHeadersMiddleware
{
    // Kənar mənbələr: Google Fonts, demo şəkillər (Unsplash) və məhsul şəkilləri (Cloudinary).
    // 'unsafe-inline' yalnız üslub üçündür: rəng nümunələri style="--swatch:..." ilə çəkilir.
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data: https://images.unsplash.com https://res.cloudinary.com";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        // OnStarting: xəta emalı başlıqları təmizlədikdən sonra da əlavə olunurlar
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["Content-Security-Policy"] = ContentSecurityPolicy;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            return Task.CompletedTask;
        });
        return _next(context);
    }
}
