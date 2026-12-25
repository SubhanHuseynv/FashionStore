using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.ViewComponents;

public class HeaderViewComponent : ViewComponent
{
    private readonly IServiceProvider _services;
    private readonly ILogger<HeaderViewComponent> _logger;

    public HeaderViewComponent(IServiceProvider services, ILogger<HeaderViewComponent> logger)
    {
        _services = services;
        _logger = logger;
    }

    /// <summary>Header 500 səhifəsində də var: baza işləməyəndə menyu kateqoriyasız göstərilir, səhifə isə açılır.</summary>
    public async Task<IViewComponentResult> InvokeAsync()
    {
        try
        {
            return View(await _services.GetRequiredService<CatalogService>().GetNavigationAsync(HttpContext.RequestAborted));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Menyu kateqoriyaları oxunmadı");
            return View(Navigation.Empty);
        }
    }
}
