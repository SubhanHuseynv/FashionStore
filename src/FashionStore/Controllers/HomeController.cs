using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class HomeController : Controller
{
    [HttpGet("/")]
    public IActionResult Index() => View();

    [HttpGet("/haqqimizda")]
    public IActionResult About() => View();

    [HttpGet("/elaqe")]
    public IActionResult Contact() => View();
}
