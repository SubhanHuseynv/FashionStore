using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Net.Http.Headers;

namespace FashionStore.Extensions;

public static class PerformanceExtensions
{
    // Şəxsi məlumat olan səhifələr sıxılmır: sıxılmış cavabın ölçüsündən məzmunu tapmağa çalışan hücumlar var (BREACH)
    private static readonly string[] PrivatePaths = { "/admin", "/hesab", "/sifaris" };

    public static IServiceCollection AddStoreCompression(this IServiceCollection services) => services
        .Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest)
        .Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest)
        .AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Append("image/svg+xml");
        });

    public static IApplicationBuilder UseStoreCompression(this IApplicationBuilder app) =>
        app.UseWhen(context => !PrivatePaths.Any(p => context.Request.Path.StartsWithSegments(p)), branch => branch.UseResponseCompression());

    /// <summary>Ünvanında versiya (?v=) olan fayl dəyişəndə ünvanı da dəyişir, ona görə bir il saxlanır.</summary>
    public static IApplicationBuilder UseStoreStaticFiles(this IApplicationBuilder app) => app.UseStaticFiles(new StaticFileOptions
    {
        OnPrepareResponse = context => context.Context.Response.Headers[HeaderNames.CacheControl] =
            context.Context.Request.Query.ContainsKey("v") ? "public,max-age=31536000,immutable" : "public,max-age=86400"
    });
}
