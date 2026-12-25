using FashionStore.Areas.Admin.Models;
using FashionStore.Models.Enums;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/reyler")]
public class ReviewsController : AdminController
{
    private readonly ReviewService _reviews;

    public ReviewsController(ReviewService reviews) => _reviews = reviews;

    [HttpGet("")]
    public async Task<IActionResult> Index(ReviewStatus status = ReviewStatus.Pending, int page = 1, CancellationToken cancellationToken = default) =>
        View(await _reviews.GetListAsync(status, page, cancellationToken));

    [HttpPost("{id:int}")]
    public async Task<IActionResult> Moderate(int id, ReviewDecision decision, ReviewStatus status = ReviewStatus.Pending)
    {
        Notify(await _reviews.ModerateAsync(id, decision), decision.Approve ? "Rəy saytda göstərilir." : "Rəy rədd edildi, saytda görünmür.");
        return RedirectToAction(nameof(Index), new { status });
    }
}
