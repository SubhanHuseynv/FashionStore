using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/mehsullar")]
public class ProductsController : AdminController
{
    private readonly ProductService _products;
    private readonly CategoryService _categories;

    public ProductsController(ProductService products, CategoryService categories)
    {
        _products = products;
        _categories = categories;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(ProductFilter filter, CancellationToken cancellationToken) => View(await _products.GetListAsync(filter, cancellationToken));

    [HttpGet("yeni")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken) =>
        View(new ProductForm { IsNew = true, Categories = await _categories.GetOptionsAsync(cancellationToken) });

    [HttpPost("yeni")]
    public async Task<IActionResult> Create(ProductForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var (result, id) = await _products.CreateAsync(form, cancellationToken);
            if (result.Succeeded)
            {
                Notify(result, "Məhsul yaradıldı və hələ gizlidir. Şəkil və variant əlavə edib satışa çıxarın.");
                return RedirectToAction(nameof(Edit), new { id });
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        form.Categories = await _categories.GetOptionsAsync(cancellationToken);
        return View(form);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await _products.GetAsync(id, cancellationToken) is { } model ? View(model) : NotFound();

    [HttpPost("{id:int}")]
    public async Task<IActionResult> Edit(int id, ProductForm form, CancellationToken cancellationToken)
    {
        form.Id = id;
        if (ModelState.IsValid)
        {
            var result = await _products.UpdateAsync(form, UserId, cancellationToken);
            if (result.Succeeded)
            {
                Notify(result, "Məhsul yadda saxlandı.");
                return RedirectToAction(nameof(Edit), new { id });
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        var model = await _products.GetAsync(id, cancellationToken);
        if (model == null) return NotFound();
        form.Categories = model.Form.Categories;
        model.Form = form;
        return View(model);
    }

    [HttpPost("{id:int}/arxivle")]
    public async Task<IActionResult> Archive(int id)
    {
        Notify(await _products.SetArchivedAsync(id, true), "Məhsul arxivləndi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/berpa")]
    public async Task<IActionResult> Restore(int id)
    {
        Notify(await _products.SetArchivedAsync(id, false), "Məhsul bərpa olundu və hələ gizlidir.");
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _products.DeletePermanentlyAsync(id, UserId, User.Identity!.Name!);
        Notify(result, "Məhsul tam silindi.");
        return result.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost("{id:int}/variantlar")]
    public async Task<IActionResult> AddVariants(int id, NewVariantsForm form)
    {
        if (!NotifyInvalid())
        {
            var (result, added) = await _products.AddVariantsAsync(id, form, UserId);
            Notify(result, $"{added} variant əlavə olundu.");
        }
        return ToSection(id, "variantlar");
    }

    [HttpPost("{id:int}/variantlar/{variantId:int}")]
    public async Task<IActionResult> UpdateVariant(int id, int variantId, VariantForm form)
    {
        if (!NotifyInvalid()) Notify(await _products.UpdateVariantAsync(id, variantId, form), "Variant yadda saxlandı.");
        return ToSection(id, "variantlar");
    }

    [HttpPost("{id:int}/variantlar/{variantId:int}/sil")]
    public async Task<IActionResult> DeleteVariant(int id, int variantId)
    {
        Notify(await _products.DeleteVariantAsync(id, variantId), "Variant silindi.");
        return ToSection(id, "variantlar");
    }

    private IActionResult ToSection(int id, string section) => RedirectToAction(nameof(Edit), "Products", new { id }, section);
}
