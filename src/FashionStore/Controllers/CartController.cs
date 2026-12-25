using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class CartController : Controller
{
    [HttpGet("/sebet")]
    public IActionResult Index() => View();
}
