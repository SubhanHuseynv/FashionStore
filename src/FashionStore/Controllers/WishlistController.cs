using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class WishlistController : Controller
{
    private const int MaxItems = 200;

    [HttpGet("/istek-siyahisi")]
    public IActionResult Index() => View();

    /// <summary>Siyahı hələ brauzerdədir (mərhələ 9-a qədər), kartlar isə serverdə hazırlanır.</summary>
    [HttpGet("/istek-siyahisi/mehsullar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Products([FromQuery(Name = "id")] int[] ids, [FromServices] CatalogService catalog, CancellationToken cancellationToken) =>
        PartialView("_ProductCards", await catalog.GetCardsAsync(ids.Take(MaxItems).ToArray(), cancellationToken));
}
