using FashionStore.Services.Catalog;
using FashionStore.Services.Marketing;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class HomeController : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index([FromServices] CatalogService catalog, [FromServices] BannerService banners, CancellationToken cancellationToken)
    {
        var home = await catalog.GetHomeAsync(cancellationToken);
        return View(home with { Banners = await banners.GetHomeAsync(home.HasDiscounts, cancellationToken) });
    }

    [HttpGet("/haqqimizda")]
    public async Task<IActionResult> About([FromServices] AboutService about, CancellationToken cancellationToken) => View(await about.GetAsync(cancellationToken));
}
