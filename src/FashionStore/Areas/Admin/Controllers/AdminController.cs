using FashionStore.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

/// <summary>Admin paneldəki bütün controller-lərin əsası: icazə hər yerdə təkrar yazılmır və unudula bilməz.</summary>
[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AdminController : Controller { }
