using FashionStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/abuneciler")]
public class SubscribersController : AdminController
{
    private readonly InboxService _inbox;

    public SubscribersController(InboxService inbox) => _inbox = inbox;

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, int page, CancellationToken cancellationToken) => View(await _inbox.GetSubscribersAsync(q, page, cancellationToken));

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id)
    {
        Notify(await _inbox.DeleteSubscriberAsync(id, UserId), "Abunəçi silindi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("csv")]
    public async Task<IActionResult> Export() => File(await _inbox.ExportSubscribersAsync(UserId), "text/csv", "abuneciler.csv");
}
