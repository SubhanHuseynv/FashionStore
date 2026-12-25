using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/reng-ve-olculer")]
public class AttributesController : AdminController
{
    private readonly AttributeService _attributes;

    public AttributesController(AttributeService attributes) => _attributes = attributes;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _attributes.GetAsync(cancellationToken));

    /// <summary>id 0 olanda yenisi yaradılır.</summary>
    [HttpPost("rengler/{id:int}")]
    public async Task<IActionResult> SaveColor(int id, ColorForm form)
    {
        if (!NotifyInvalid()) Notify(await _attributes.SaveColorAsync(id, form), "Rəng yadda saxlandı.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("rengler/{id:int}/sil")]
    public async Task<IActionResult> DeleteColor(int id)
    {
        Notify(await _attributes.DeleteColorAsync(id), "Rəng silindi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("olculer/{id:int}")]
    public async Task<IActionResult> SaveSize(int id, SizeForm form)
    {
        if (!NotifyInvalid()) Notify(await _attributes.SaveSizeAsync(id, form), "Ölçü yadda saxlandı.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("olculer/{id:int}/sil")]
    public async Task<IActionResult> DeleteSize(int id)
    {
        Notify(await _attributes.DeleteSizeAsync(id), "Ölçü silindi.");
        return RedirectToAction(nameof(Index));
    }
}
