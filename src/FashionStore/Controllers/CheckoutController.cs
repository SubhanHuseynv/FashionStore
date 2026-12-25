using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class CheckoutController : Controller
{
    [HttpGet("/sifaris")]
    public IActionResult Index() => View();

    [HttpGet("/sifaris/tamamlandi")]
    public IActionResult Success() => View();
}
