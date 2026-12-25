using System.Security.Claims;
using FashionStore.Filters;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class ProductController : Controller
{
    private const string ProductUrl = "/mehsul/{slug:regex(^[[a-z0-9-]]+$):maxlength(220)}";

    private readonly CatalogService _catalog;
    private readonly ReviewService _reviews;

    public ProductController(CatalogService catalog, ReviewService reviews)
    {
        _catalog = catalog;
        _reviews = reviews;
    }

    [HttpGet(ProductUrl)]
    public Task<IActionResult> Details(string slug, int reviewPage = 1, CancellationToken cancellationToken = default) => PageAsync(slug, reviewPage, null, cancellationToken);

    /// <summary>Girişdən sonra müştəri birbaşa rəylər bölməsinə qayıdır.</summary>
    [HttpGet(ProductUrl + "/rey")]
    public IActionResult Review(string slug) => RedirectToReviews(slug);

    [Authorize]
    [LimitAttempts]
    [HttpPost(ProductUrl + "/rey")]
    public async Task<IActionResult> Review(string slug, ReviewForm form)
    {
        if (await _catalog.GetProductAsync(slug, default) is not { } model) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await _reviews.SaveAsync(model.Product.Id, UserId!.Value, form);
            if (result.Succeeded)
            {
                TempData["Notice"] = "Təşəkkür edirik! Rəyiniz qəbul olundu.";
                return RedirectToReviews(slug);
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        return await PageAsync(slug, 1, form, default);
    }

    private Guid? UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private IActionResult RedirectToReviews(string slug) => RedirectToAction(nameof(Details), null, new { slug }, "reyler");

    private async Task<IActionResult> PageAsync(string slug, int reviewPage, ReviewForm? form, CancellationToken cancellationToken) =>
        await _catalog.GetProductAsync(slug, cancellationToken) is { } model
            ? View(nameof(Details), model with { Reviews = await _reviews.GetSectionAsync(model.Product.Id, UserId, reviewPage, form, cancellationToken) })
            : NotFound();
}
