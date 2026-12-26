using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ErrorController : Controller
{
    /// <summary>
    /// Uğursuz sorğu istənilən HTTP metodu ilə bura yönələ bilər, ona görə metod məhdudlaşdırılmır.
    /// Kod parametr kimi bağlanmır: bağlama zədəli formanı yenidən oxuyub 400 əvəzinə 500 verərdi.
    /// </summary>
    [Route("/xeta/{code:int=500}")]
    public IActionResult Index()
    {
        var code = int.Parse((string)RouteData.Values["code"]!);
        // Ünvanı əl ilə açan ziyarətçi error loguna saxta 500 yaza bilməsin; 403-ə isə giriş qaydası yönləndirir
        var isError = HttpContext.Features.Get<IExceptionHandlerFeature>() != null || HttpContext.Features.Get<IStatusCodeReExecuteFeature>() != null;
        if (!isError && code != StatusCodes.Status403Forbidden) code = StatusCodes.Status404NotFound;

        Response.StatusCode = code is >= 400 and <= 599 ? code : StatusCodes.Status500InternalServerError;
        if (code == StatusCodes.Status404NotFound) return View("NotFound");
        ViewData["RequestId"] = HttpContext.TraceIdentifier; // logdakı RequestId ilə eynidir
        return View("Error");
    }
}
