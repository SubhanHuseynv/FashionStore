using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class ProductController : Controller
{
    [HttpGet("/mehsul/{slug:regex(^[[a-z0-9-]]+$):maxlength(220)}")]
    public async Task<IActionResult> Details(string slug, [FromServices] CatalogService catalog, CancellationToken cancellationToken) =>
        await catalog.GetProductAsync(slug, cancellationToken) is { } model ? View(model) : NotFound();
}
