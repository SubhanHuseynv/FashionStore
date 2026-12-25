using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class AccountController : Controller
{
    [HttpGet("/hesab/giris")]
    public IActionResult Login() => View();
}
