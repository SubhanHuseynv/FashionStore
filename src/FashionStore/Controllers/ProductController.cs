using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class ProductController : Controller
{
    [HttpGet("/mehsul/{slug:regex(^[[a-z0-9-]]+$):maxlength(200)}")]
    public IActionResult Details(string slug) => View(model: slug);
}
