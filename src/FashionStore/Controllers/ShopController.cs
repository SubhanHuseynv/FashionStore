using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class ShopController : Controller
{
    [HttpGet("/magaza")]
    public IActionResult Index() => View();
}
