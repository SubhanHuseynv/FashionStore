using FashionStore.Areas.Admin.Models;
using FashionStore.Models.ViewModels;
using FashionStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/musteriler")]
public class CustomersController : AdminController
{
    private readonly CustomerService _customers;

    public CustomersController(CustomerService customers) => _customers = customers;

    [HttpGet("")]
    public async Task<IActionResult> Index(CustomerFilter filter, CancellationToken cancellationToken) => View(await _customers.GetListAsync(filter, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, int page, CancellationToken cancellationToken) =>
        await _customers.GetDetailsAsync(id, null, page, cancellationToken) is { } model ? View(model) : NotFound();

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, [Bind(Prefix = "Profile.Form")] ProfileViewModel form, CancellationToken cancellationToken)
    {
        if (!NotifyInvalid()) Notify(await _customers.UpdateAsync(id, form, UserId), "Müştəri məlumatları yadda saxlandı.");
        if (TempData.Peek("Error") == null) return RedirectToAction(nameof(Details), new { id });
        ModelState.Clear(); // xəta yuxarıda göstərilir, yazılan dəyərlər model ilə qalır
        return await _customers.GetDetailsAsync(id, form, 1, cancellationToken) is { } model ? View(model) : NotFound();
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> SetActive(Guid id, CustomerStatusForm form)
    {
        if (!NotifyInvalid()) Notify(await _customers.SetActiveAsync(id, form, UserId), form.IsActive ? "Hesab aktiv edildi." : "Hesab deaktiv edildi.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
