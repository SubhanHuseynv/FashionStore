using FashionStore.Filters;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class ShopController : Controller
{
    private readonly CatalogService _catalog;

    public ShopController(CatalogService catalog) => _catalog = catalog;

    // Bölmə və kateqoriya səhifələri sayılmır: axtarış botları onları gəzir
    [LimitAttempts(AttemptKind.Search, WhenQuery = new[] { "q", "size", "color", "minPrice", "maxPrice" })]
    [HttpGet("/magaza")]
    public async Task<IActionResult> Index(ShopQuery filter, [FromServices] StoreContext store, CancellationToken cancellationToken) =>
        View(await _catalog.SearchAsync(filter, cancellationToken) with { Currency = store.Currency });

    /// <summary>Header-dəki axtarış pəncərəsi üçün HTML parçası.</summary>
    [LimitAttempts(AttemptKind.Search)]
    [HttpGet("/magaza/axtar")]
    public async Task<IActionResult> Suggest(string? q, CancellationToken cancellationToken) =>
        PartialView("_SearchResults", await _catalog.SuggestAsync(q, 4, cancellationToken));
}
