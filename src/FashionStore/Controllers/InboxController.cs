using FashionStore.Extensions;
using FashionStore.Filters;
using FashionStore.Models.ViewModels;
using FashionStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

/// <summary>Əlaqə formu və xəbər bülleteninə abunə.</summary>
public class InboxController : Controller
{
    private const string Subscribed = "Təşəkkür edirik, abunəliyiniz qeydə alındı.";

    [HttpGet("/elaqe")]
    public IActionResult Contact() => View(new ContactForm());

    [LimitAttempts]
    [HttpPost("/elaqe")]
    public async Task<IActionResult> Contact(ContactForm form, [FromServices] InboxService inbox)
    {
        if (!ModelState.IsValid) return View(form);
        await inbox.SendMessageAsync(form);
        TempData["Notice"] = "Təşəkkür edirik, mesajınız göndərildi.";
        return RedirectToAction(nameof(Contact), null, null, "contactForm");
    }

    [HttpGet("/bulleten")]
    public IActionResult Subscribe() => LocalRedirect("/#newsletterForm");

    /// <summary>Skript JSON alır, JavaScript-siz form isə göndərildiyi səhifəyə qayıdır.</summary>
    [LimitAttempts]
    [HttpPost("/bulleten")]
    public async Task<IActionResult> Subscribe(NewsletterForm form, [FromServices] InboxService inbox)
    {
        var error = ModelState.IsValid ? null : ModelState.FieldError(nameof(form.Email)) ?? "E-poçtu düzgün yazın.";
        if (error == null) await inbox.SubscribeAsync(form);
        if (Request.Headers["X-Requested-With"] == "fetch") return Json(new { Succeeded = error == null, Message = error ?? Subscribed });
        TempData[error == null ? "NewsletterNotice" : "NewsletterError"] = error ?? Subscribed;
        return LocalRedirect((Url.IsLocalUrl(form.ReturnUrl) ? form.ReturnUrl!.Split('#')[0] : "/") + "#newsletterForm");
    }
}
