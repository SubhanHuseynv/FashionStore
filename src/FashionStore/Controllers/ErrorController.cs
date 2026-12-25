using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ErrorController : Controller
{
    /// <summary>Uğursuz sorğu istənilən HTTP metodu ilə bura yönələ bilər, ona görə metod məhdudlaşdırılmır.</summary>
    [Route("/xeta/{code:int=500}")]
    public IActionResult Index(int code)
    {
        if (code == StatusCodes.Status404NotFound)
        {
            Response.StatusCode = code;
            return View("NotFound");
        }

        Response.StatusCode = code is >= 400 and <= 599 ? code : StatusCodes.Status500InternalServerError;
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View("Error");
    }
}
