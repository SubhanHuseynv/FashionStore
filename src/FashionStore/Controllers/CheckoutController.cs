using FashionStore.Filters;
using FashionStore.Models.ViewModels;
using FashionStore.Services;
using FashionStore.Services.Orders;
using FashionStore.Services.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CheckoutController : Controller
{
    private readonly CheckoutService _checkout;
    private readonly ShopperIdentity _identity;

    public CheckoutController(CheckoutService checkout, ShopperIdentity identity)
    {
        _checkout = checkout;
        _identity = identity;
    }

    [HttpGet("/sifaris")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await _checkout.GetPageAsync(await _checkout.CreateFormAsync(_identity.Current, cancellationToken), _identity.Current, cancellationToken));

    [LimitAttempts]
    [HttpPost("/sifaris")]
    public async Task<IActionResult> Index(CheckoutForm form, [FromServices] AttemptLimiter limiter)
    {
        if (ModelState.IsValid && !limiter.TryAcquire(AttemptKind.Order, HttpContext.Connection.RemoteIpAddress))
        {
            ModelState.AddModelError("", "Bu şəbəkədən çox sayda sifariş göndərilib. Bir az sonra yenidən cəhd edin və ya bizə zəng edin.");
        }
        else if (ModelState.IsValid)
        {
            var result = await _checkout.CreateOrderAsync(form, _identity.Current);
            if (result.Succeeded) return RedirectToAction(nameof(Track), new { token = form.Token });
            ModelState.AddModelError(result.Field, result.Error!);
        }
        if (!SecretToken.IsValid(form.Token)) form.Token = SecretToken.Create();
        return View(await _checkout.GetPageAsync(form, _identity.Current, default));
    }

    /// <summary>Token sorğu parametrindədir, yolda yox: sorğu logu yalnız yolu yazır.</summary>
    [HttpGet("/sifaris/izle")]
    public async Task<IActionResult> Track(string? token, CancellationToken cancellationToken) =>
        await _checkout.FindByTokenAsync(token, cancellationToken) is { } order ? View(order) : NotFound();
}
