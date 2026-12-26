using FashionStore.Services.Images;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FashionStore.Areas.Admin;

/// <summary>
/// Admin formalarının ölçü həddi. Server sorğunu yarıda kəssə, brauzer bizim səhifəni yox, "bağlantı kəsildi" xətasını göstərir.
/// Ona görə artıq hissə oxunub atılır (saxlanmır) və 413 səhifəsi açılır. Yalnız admin üçündür: başqasına server boş yerə trafik sərf etmir.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class UploadLimitAttribute : Attribute, IAsyncAuthorizationFilter, IOrderedFilter
{
    private const long MaxDiscardedBytes = 300 * 1024 * 1024;

    public int Order => 900; // CSRF yoxlaması (1000) formanı oxuyur, hədd ondan əvvəl qoyulmalıdır

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;
        var limit = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        var isTooLarge = request.ContentLength > ImageUploader.MaxRequestBytes;
        if (limit is { IsReadOnly: false }) limit.MaxRequestBodySize = isTooLarge ? MaxDiscardedBytes : ImageUploader.MaxRequestBytes;
        if (!isTooLarge) return;

        if (request.ContentLength <= MaxDiscardedBytes) await request.Body.CopyToAsync(Stream.Null, context.HttpContext.RequestAborted);
        context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
    }
}
