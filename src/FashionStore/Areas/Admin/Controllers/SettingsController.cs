using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/ayarlar")]
public class SettingsController : AdminController
{
    private readonly SettingsService _settings;

    public SettingsController(SettingsService settings) => _settings = settings;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _settings.GetFormAsync(cancellationToken));

    [HttpPost("")]
    public async Task<IActionResult> Index(SettingsForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await _settings.SaveAsync(form, UserId, cancellationToken);
            if (result.Succeeded)
            {
                Notify(result, "Ayarlar yadda saxlandı.");
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        await _settings.FillAsync(form, cancellationToken);
        return View(form);
    }
}
