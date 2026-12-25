using FashionStore.Filters;
using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;
using FashionStore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController : Controller
{
    private readonly AccountService _accounts;

    public AccountController(AccountService accounts) => _accounts = accounts;

    [Authorize]
    [HttpGet("/hesab")]
    public async Task<IActionResult> Index([FromServices] UserManager<ApplicationUser> userManager)
    {
        var user = await userManager.GetUserAsync(User);
        return user == null ? Challenge() : View(user);
    }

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
            ModelState.AddModelError("Password", "E-poçt və ya şifrə yanlışdır. 5 uğursuz cəhddən sonra giriş 15 dəqiqə bağlanır.");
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
            if (result.Succeeded) return RedirectBack(model.ReturnUrl);
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code.StartsWith("Password") ? "Password" : "Email", error.Description);
        }
        return View("Login", new AuthPageViewModel { IsRegister = true, ReturnUrl = model.ReturnUrl, Register = model });
    }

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

    private bool IsSignedIn => User.Identity?.IsAuthenticated == true;

    private IActionResult RedirectBack(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
}
