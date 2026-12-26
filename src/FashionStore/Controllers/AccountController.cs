using System.Security.Claims;
using FashionStore.Filters;
using FashionStore.Models.ViewModels;
using FashionStore.Services;
using FashionStore.Services.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController : Controller
{
    private readonly AccountService _accounts;

    public AccountController(AccountService accounts) => _accounts = accounts;

    [Authorize]
    [HttpGet("/hesab")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _accounts.GetProfileAsync(UserId, null, cancellationToken));

    [Authorize]
    [HttpPost("/hesab")]
    public async Task<IActionResult> Index(ProfileViewModel form)
    {
        if (ModelState.IsValid && Check(await _accounts.UpdateProfileAsync(UserId, form)))
        {
            TempData["Notice"] = "Məlumatlarınız yadda saxlanıldı.";
            return RedirectToAction(nameof(Index));
        }
        return View(await _accounts.GetProfileAsync(UserId, form, default));
    }

    [Authorize]
    [HttpGet("/hesab/sifre")]
    public IActionResult ChangePassword() => View();

    [Authorize]
    [LimitAttempts]
    [HttpPost("/hesab/sifre")]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid || !Check(await _accounts.ChangePasswordAsync(UserId, model))) return View();
        TempData["Notice"] = "Şifrəniz dəyişdi. Digər cihazlardakı sessiyalar bağlanır.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
    [HttpGet("/hesab/sifarisler")]
    public async Task<IActionResult> Orders([FromServices] OrderQueryService orders, int page = 1, CancellationToken cancellationToken = default) =>
        View(await orders.GetCustomerListAsync(UserId, page, cancellationToken));

    [Authorize]
    [HttpGet("/hesab/sifarisler/{number}")]
    public async Task<IActionResult> Order(string number, [FromServices] OrderQueryService orders, CancellationToken cancellationToken) =>
        await orders.GetCustomerOrderAsync(UserId, number, cancellationToken) is { } order ? View(order) : NotFound();

    [HttpGet("/hesab/giris")]
    public IActionResult Login(string? returnUrl) =>
        IsSignedIn ? RedirectBack(returnUrl) : View(new AuthPageViewModel { ReturnUrl = returnUrl });

    [LimitAttempts]
    [HttpPost("/hesab/giris")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (ModelState.IsValid)
        {
            if (await _accounts.LoginAsync(model)) return RedirectBack(model.ReturnUrl);
            ModelState.AddModelError("Password", "E-poçt və ya şifrə yanlışdır, ya da e-poçt hələ təsdiqlənməyib. Yeni qeydiyyatdan keçmisinizsə, məktubdakı linki açın. 5 uğursuz cəhddən sonra giriş 15 dəqiqə bağlanır.");
        }
        return View(new AuthPageViewModel { ReturnUrl = model.ReturnUrl, LoginEmail = model.Email });
    }

    [HttpGet("/hesab/qeydiyyat")]
    public IActionResult Register(string? returnUrl) =>
        IsSignedIn ? RedirectBack(returnUrl) : View("Login", new AuthPageViewModel { IsRegister = true, ReturnUrl = returnUrl });

    [LimitAttempts]
    [HttpPost("/hesab/qeydiyyat")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await _accounts.RegisterAsync(model);
            if (result.Succeeded) return View("RegisterSent", model.Email!.Trim());
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code.StartsWith("Password") ? "Password" : "Email", error.Description);
        }
        return View("Login", new AuthPageViewModel { IsRegister = true, ReturnUrl = model.ReturnUrl, Register = model });
    }

    [HttpGet("/hesab/tesdiq")]
    public IActionResult ConfirmEmail(Guid userId, string? token, string? returnUrl) =>
        View(new ConfirmEmailViewModel { UserId = userId, Token = token, ReturnUrl = returnUrl });

    [LimitAttempts]
    [HttpPost("/hesab/tesdiq")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailViewModel model) =>
        ModelState.IsValid && Check(await _accounts.ConfirmEmailAsync(model)) ? RedirectBack(model.ReturnUrl) : View(model);

    [HttpPost("/hesab/cixis")]
    public async Task<IActionResult> Logout()
    {
        await _accounts.LogoutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet("/hesab/sifre-berpasi")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [LimitAttempts]
    [HttpPost("/hesab/sifre-berpasi")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        await _accounts.RequestPasswordResetAsync(model.Email!);
        ViewData["Sent"] = true;
        return View(model);
    }

    [HttpGet("/hesab/yeni-sifre")]
    public IActionResult ResetPassword(Guid userId, string? token) => View(new ResetPasswordViewModel { UserId = userId, Token = token });

    [LimitAttempts]
    [HttpPost("/hesab/yeni-sifre")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await _accounts.ResetPasswordAsync(model);
            if (result.Succeeded)
            {
                TempData["Notice"] = "Şifrəniz dəyişdi. Yeni şifrə ilə daxil olun.";
                return RedirectToAction(nameof(Login));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code.StartsWith("Password") ? "Password" : "Token", error.Description);
        }
        return View(model);
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private bool Check(OperationResult result)
    {
        if (!result.Succeeded) ModelState.AddModelError(result.Field, result.Error!);
        return result.Succeeded;
    }

    private bool IsSignedIn => User.Identity?.IsAuthenticated == true;

    private IActionResult RedirectBack(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
}
