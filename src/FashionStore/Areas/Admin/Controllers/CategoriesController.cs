using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/kateqoriyalar")]
public class CategoriesController : AdminController
{
    private readonly CategoryService _categories;

    public CategoriesController(CategoryService categories) => _categories = categories;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _categories.GetTreeAsync(cancellationToken));

    [HttpGet("yeni")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var form = new CategoryForm();
        await _categories.FillAsync(form, cancellationToken);
        return View("Edit", form);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await _categories.GetFormAsync(id, cancellationToken) is { } form ? View(form) : NotFound();

    [HttpPost("yeni")]
    public Task<IActionResult> Create(CategoryForm form, CancellationToken cancellationToken) => SaveAsync(0, form, cancellationToken);

    [HttpPost("{id:int}")]
    public Task<IActionResult> Edit(int id, CategoryForm form, CancellationToken cancellationToken) => SaveAsync(id, form, cancellationToken);

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        Notify(await _categories.DeleteAsync(id), "Kateqoriya silindi.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(int id, CategoryForm form, CancellationToken cancellationToken)
    {
        form.Id = id;
        if (ModelState.IsValid)
        {
            var result = await _categories.SaveAsync(form, cancellationToken);
            if (result.Succeeded)
            {
                Notify(result, "Kateqoriya yadda saxlandı.");
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        await _categories.FillAsync(form, cancellationToken);
        return View("Edit", form);
    }
}
