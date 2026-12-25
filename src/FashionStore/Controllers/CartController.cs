using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class CartController : Controller
{
    private const int MaxLines = 200;

    [HttpGet("/sebet")]
    public IActionResult Index() => View();

    /// <summary>Səbət hələ brauzerdədir (mərhələ 9-a qədər), ad, qiymət və stok isə həmişə buradan oxunur.</summary>
    [HttpGet("/sebet/variantlar")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Variants([FromQuery(Name = "id")] int[] ids, [FromServices] CatalogService catalog, CancellationToken cancellationToken) =>
        Json(await catalog.GetCartVariantsAsync(ids.Take(MaxLines).ToArray(), cancellationToken));
}
