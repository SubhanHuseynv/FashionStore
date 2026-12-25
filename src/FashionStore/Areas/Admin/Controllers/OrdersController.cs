using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Orders;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/sifarisler")]
public class OrdersController : AdminController
{
    private readonly OrderQueryService _orders;
    private readonly OrderStatusService _status;

    public OrdersController(OrderQueryService orders, OrderStatusService status)
    {
        _orders = orders;
        _status = status;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(OrderFilter filter, CancellationToken cancellationToken) => View(await _orders.GetListAsync(filter, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken) =>
        await _orders.GetDetailsAsync(id, cancellationToken) is { } model ? View(model) : NotFound();

    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, OrderStatusForm form)
    {
        if (!NotifyInvalid()) Notify(await _status.ChangeAsync(id, form, UserId), "Status dəyişdi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:int}/qaytarma")]
    public async Task<IActionResult> ConfirmReturn(int id, OrderReturnForm form)
    {
        if (!NotifyInvalid()) Notify(await _status.ConfirmReturnAsync(id, form, UserId), "Mal stoka qaytarıldı.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
