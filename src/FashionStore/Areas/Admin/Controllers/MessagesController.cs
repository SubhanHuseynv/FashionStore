using FashionStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/mesajlar")]
public class MessagesController : AdminController
{
    private readonly InboxService _inbox;

    public MessagesController(InboxService inbox) => _inbox = inbox;

    [HttpGet("")]
    public async Task<IActionResult> Index(bool all, int page, CancellationToken cancellationToken) => View(await _inbox.GetMessagesAsync(all, page, cancellationToken));

    [HttpPost("{id:int}")]
    public async Task<IActionResult> SetRead(int id, bool isRead, bool all)
    {
        Notify(await _inbox.SetReadAsync(id, isRead), isRead ? "Mesaj oxunmuş kimi qeyd edildi." : "Mesaj oxunmamış kimi qeyd edildi.");
        return RedirectToAction(nameof(Index), new { all });
    }

    [HttpPost("{id:int}/sil")]
    public async Task<IActionResult> Delete(int id, bool all)
    {
        Notify(await _inbox.DeleteMessageAsync(id, UserId), "Mesaj silindi.");
        return RedirectToAction(nameof(Index), new { all });
    }
}
