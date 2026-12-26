using FashionStore.Filters;
using FashionStore.Services.Catalog;
using FashionStore.Services.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class WishlistController : Controller
{
    private readonly WishlistService _wishlist;
    private readonly ShopperIdentity _identity;

    public WishlistController(WishlistService wishlist, ShopperIdentity identity)
    {
        _wishlist = wishlist;
        _identity = identity;
    }

    [HttpGet("/istek-siyahisi")]
    public async Task<IActionResult> Index([FromServices] CatalogService catalog, CancellationToken cancellationToken) =>
        View(await catalog.GetCardsAsync(await _wishlist.GetIdsAsync(_identity.Current, cancellationToken), cancellationToken));

    /// <summary>İstənilən son vəziyyət göndərilir ("dəyiş" yox), ona görə təkrar sorğu nəticəni pozmur.</summary>
    [HttpPost("/istek-siyahisi")]
    [LimitAttempts(AttemptKind.Cart)]
    public async Task<IActionResult> Set(int productId, bool added)
    {
        string? message = null;
        var shopper = added ? _identity.GetOrCreate() : _identity.Current;
        if (added) message = await _wishlist.AddAsync(shopper!, productId);
        else if (shopper != null) await _wishlist.RemoveAsync(shopper, productId);
        return Json(new { Message = message, Ids = await _wishlist.GetIdsAsync(shopper, default) });
    }
}
