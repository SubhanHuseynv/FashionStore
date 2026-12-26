using System.Security.Claims;
using FashionStore.Models.Entities;
using FashionStore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

/// <summary>Admin paneldəki bütün controller-lərin əsası: icazə hər yerdə təkrar yazılmır və unudula bilməz.</summary>
[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
[UploadLimit]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AdminController : Controller
{
    protected Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Kiçik formaların nəticəsi yönləndirmədən sonra səhifənin yuxarısında göstərilir (_AdminLayout).</summary>
    protected void Notify(OperationResult result, string success) => TempData[result.Succeeded ? "Success" : "Error"] = result.Error ?? success;

    /// <summary>Validator xətası varsa bildirir və true qaytarır.</summary>
    protected bool NotifyInvalid()
    {
        if (ModelState.IsValid) return false;
        TempData["Error"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => m.Length > 0) ?? "Məlumat düzgün deyil.";
        return true;
    }
}
