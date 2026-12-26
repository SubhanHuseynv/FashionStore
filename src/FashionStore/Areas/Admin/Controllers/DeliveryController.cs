using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/catdirilma")]
public class DeliveryController : AdminController
{
    private readonly DeliveryService _delivery;

    public DeliveryController(DeliveryService delivery) => _delivery = delivery;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _delivery.GetListAsync(cancellationToken));

    [HttpGet("yeni")]
    public IActionResult Create() => View("Edit", new DeliveryForm());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await _delivery.GetFormAsync(id, cancellationToken) is { } form ? View(form) : NotFound();

    [HttpPost("yeni")]
    public Task<IActionResult> Create(DeliveryForm form) => SaveAsync(0, form);

    [HttpPost("{id:int}")]
    public Task<IActionResult> Edit(int id, DeliveryForm form) => SaveAsync(id, form);

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        Notify(await _delivery.DeleteAsync(id, UserId), "Çatdırılma üsulu silindi.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(int id, DeliveryForm form)
    {
        form.Id = id;
        if (ModelState.IsValid)
        {
            var result = await _delivery.SaveAsync(form, UserId);
            if (result.Succeeded)
            {
                Notify(result, "Çatdırılma üsulu yadda saxlandı.");
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        return View("Edit", form);
    }
}
