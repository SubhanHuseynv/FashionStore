using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class ShopController : Controller
{
    private readonly CatalogService _catalog;

    public ShopController(CatalogService catalog) => _catalog = catalog;

    [HttpGet("/magaza")]
    public async Task<IActionResult> Index(ShopQuery filter, CancellationToken cancellationToken) => View(await _catalog.SearchAsync(filter, cancellationToken));

    /// <summary>Header-dəki axtarış pəncərəsi üçün HTML parçası.</summary>
    [HttpGet("/magaza/axtar")]
    public async Task<IActionResult> Suggest(string? q, CancellationToken cancellationToken) =>
        PartialView("_SearchResults", await _catalog.SuggestAsync(q, 4, cancellationToken));
}
