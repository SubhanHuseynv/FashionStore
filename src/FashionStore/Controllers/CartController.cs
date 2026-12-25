using FashionStore.Models.ViewModels;
using FashionStore.Services.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

/// <summary>Səbətin sahibi heç vaxt parametrlə gəlmir: ShopperIdentity onu sessiyadan və ya qonaq cookie-sindən oxuyur.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CartController : Controller
{
    private readonly CartService _cart;
    private readonly ShopperIdentity _identity;

    public CartController(CartService cart, ShopperIdentity identity)
    {
        _cart = cart;
        _identity = identity;
    }

    [HttpGet("/sebet")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _cart.GetAsync(_identity.Current, cancellationToken));

    /// <summary>Sifariş səhifəsinin yekun bloku üçün.</summary>
    [HttpGet("/sebet/melumat")]
    public async Task<IActionResult> Data(CancellationToken cancellationToken) => Json(await _cart.GetAsync(_identity.Current, cancellationToken));

    [HttpPost("/sebet/elave")]
    public async Task<IActionResult> Add(int variantId, int quantity)
    {
        var shopper = _identity.GetOrCreate();
        var change = await _cart.AddAsync(shopper, variantId, quantity);
        return Json(new { change.Succeeded, change.Message, Count = await _cart.CountAsync(shopper, default) });
    }

    [HttpPost("/sebet/say")]
    public async Task<IActionResult> SetQuantity(int variantId, int quantity) =>
        await ChangedAsync(_identity.Current is { } shopper ? await _cart.SetQuantityAsync(shopper, variantId, quantity) : new CartChange(false));

    [HttpPost("/sebet/sil")]
    public async Task<IActionResult> Remove(int variantId)
    {
        if (_identity.Current is { } shopper) await _cart.RemoveAsync(shopper, variantId);
        return await ChangedAsync(new CartChange(true, "Məhsul səbətdən silindi."));
    }

    /// <summary>Skript yenilənmiş səbəti HTML kimi alır, JavaScript-siz form isə səbət səhifəsinə qayıdır.</summary>
    private async Task<IActionResult> ChangedAsync(CartChange change)
    {
        if (Request.Headers["X-Requested-With"] != "fetch")
        {
            TempData["CartMessage"] = change.Message;
            return RedirectToAction(nameof(Index));
        }
        ViewData["Message"] = change.Message;
        return PartialView("_Cart", await _cart.GetAsync(_identity.Current, default));
    }
}
