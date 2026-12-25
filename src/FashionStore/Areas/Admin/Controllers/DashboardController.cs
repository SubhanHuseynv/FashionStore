using FashionStore.Areas.Admin.Models;
using FashionStore.Extensions;
using FashionStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

public class DashboardController : AdminController
{
    [HttpGet("/admin")]
    public async Task<IActionResult> Index(int? days, DateTime? from, DateTime? to,
        [FromServices] DashboardService dashboard, CancellationToken cancellationToken) =>
        View(await dashboard.GetAsync(ReportPeriod.Create(days, from, to, StoreClock.Today), cancellationToken));
}
