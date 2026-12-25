using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class HomeController : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index([FromServices] CatalogService catalog, CancellationToken cancellationToken) =>
        View(await catalog.GetHomeAsync(cancellationToken));

    [HttpGet("/haqqimizda")]
    public IActionResult About() => View();

    [HttpGet("/elaqe")]
    public IActionResult Contact() => View();
}
