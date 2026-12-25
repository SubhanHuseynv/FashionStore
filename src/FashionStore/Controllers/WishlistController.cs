using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class WishlistController : Controller
{
    [HttpGet("/istek-siyahisi")]
    public IActionResult Index() => View();
}
