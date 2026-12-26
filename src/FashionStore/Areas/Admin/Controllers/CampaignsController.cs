using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Marketing;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/kampaniyalar")]
public class CampaignsController : AdminController
{
    private const int MaxValues = 10_000; // hər seçilmiş məhsul bir dəyərdir

    private readonly CampaignService _campaigns;

    public CampaignsController(CampaignService campaigns) => _campaigns = campaigns;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _campaigns.GetListAsync(cancellationToken));

    [HttpGet("yeni")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var form = new CampaignForm();
        await _campaigns.FillAsync(form, cancellationToken);
        return View("Edit", form);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await _campaigns.GetFormAsync(id, cancellationToken) is { } form ? View(form) : NotFound();

    [HttpPost("yeni")]
    [RequestFormLimits(ValueCountLimit = MaxValues)]
    public Task<IActionResult> Create(CampaignForm form, CancellationToken cancellationToken) => SaveAsync(0, form, cancellationToken);

    [HttpPost("{id:int}")]
    [RequestFormLimits(ValueCountLimit = MaxValues)]
    public Task<IActionResult> Edit(int id, CampaignForm form, CancellationToken cancellationToken) => SaveAsync(id, form, cancellationToken);

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        Notify(await _campaigns.DeleteAsync(id, UserId), "Kampaniya silindi.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(int id, CampaignForm form, CancellationToken cancellationToken)
    {
        form.Id = id;
        if (ModelState.IsValid)
        {
            var result = await _campaigns.SaveAsync(form, UserId);
            if (result.Succeeded)
            {
                Notify(result, "Kampaniya yadda saxlandı.");
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(result.Field, result.Error!);
        }
        await _campaigns.FillAsync(form, cancellationToken);
        return View("Edit", form);
    }
}
