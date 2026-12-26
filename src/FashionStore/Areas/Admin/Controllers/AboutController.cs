using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/haqqimizda")]
public class AboutController : AdminController
{
    private readonly AboutService _about;

    public AboutController(AboutService about) => _about = about;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _about.GetFormAsync(cancellationToken));

    [HttpPost("")]
    public async Task<IActionResult> Index(AboutForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await _about.SaveAsync(form, UserId, cancellationToken);
            if (result.Succeeded)
            {
                Notify(result, "Səhifə yadda saxlandı.");
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        await _about.FillAsync(form, cancellationToken);
        return View(form);
    }
}
