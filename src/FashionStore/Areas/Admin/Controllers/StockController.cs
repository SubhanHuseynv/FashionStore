using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/stok")]
public class StockController : AdminController
{
    private readonly StockService _stock;

    public StockController(StockService stock) => _stock = stock;

    [HttpGet("")]
    public async Task<IActionResult> Index(StockFilter filter, CancellationToken cancellationToken) => View(await _stock.GetListAsync(filter, cancellationToken));

    [HttpGet("{variantId:int}")]
    public async Task<IActionResult> Details(int variantId, CancellationToken cancellationToken) =>
        await _stock.GetDetailsAsync(variantId, cancellationToken) is { } model ? View(model) : NotFound();

    [HttpPost("{variantId:int}")]
    public async Task<IActionResult> Adjust(int variantId, StockForm form)
    {
        if (!NotifyInvalid())
        {
            var quantity = form.Quantity!.Value;
            Notify(await _stock.AdjustAsync(variantId, form.IsDecrease ? -quantity : quantity, form.Note, UserId), "Stok yeniləndi.");
        }
        return RedirectToAction(nameof(Details), new { variantId });
    }
}
