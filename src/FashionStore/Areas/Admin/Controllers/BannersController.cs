using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Marketing;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/bannerler")]
public class BannersController : AdminController
{
    private readonly BannerService _banners;

    public BannersController(BannerService banners) => _banners = banners;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _banners.GetListAsync(cancellationToken));

    [HttpGet("yeni")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var form = new BannerForm();
        await _banners.FillAsync(form, cancellationToken);
        return View("Edit", form);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await _banners.GetFormAsync(id, cancellationToken) is { } form ? View(form) : NotFound();

    [HttpPost("yeni")]
    public Task<IActionResult> Create(BannerForm form, CancellationToken cancellationToken) => SaveAsync(0, form, cancellationToken);

    [HttpPost("{id:int}")]
    public Task<IActionResult> Edit(int id, BannerForm form, CancellationToken cancellationToken) => SaveAsync(id, form, cancellationToken);

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        Notify(await _banners.DeleteAsync(id), "Banner silindi.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(int id, BannerForm form, CancellationToken cancellationToken)
    {
        form.Id = id;
        if (ModelState.IsValid)
        {
            var result = await _banners.SaveAsync(form, cancellationToken);
            if (result.Succeeded)
            {
                Notify(result, "Banner yadda saxlandı.");
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        await _banners.FillAsync(form, cancellationToken);
        return View("Edit", form);
    }
}
