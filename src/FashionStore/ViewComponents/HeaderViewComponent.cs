using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using FashionStore.Services.Shopping;
using Microsoft.AspNetCore.Antiforgery;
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

    /// <summary>Header 500 səhifəsində də var: baza işləməyəndə menyu və sayğaclar boş göstərilir, səhifə isə açılır.</summary>
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var model = new HeaderViewModel(Navigation.Empty, 0, Array.Empty<int>(), null);
        try
        {
            var cancellationToken = HttpContext.RequestAborted;
            model = model with { RequestToken = _services.GetRequiredService<IAntiforgery>().GetAndStoreTokens(HttpContext).RequestToken };
            model = model with { Navigation = await _services.GetRequiredService<CatalogService>().GetNavigationAsync(cancellationToken) };
            if (_services.GetRequiredService<ShopperIdentity>().Current is { } shopper)
            {
                model = model with
                {
                    CartCount = await _services.GetRequiredService<CartService>().CountAsync(shopper, cancellationToken),
                    WishlistIds = await _services.GetRequiredService<WishlistService>().GetIdsAsync(shopper, cancellationToken)
                };
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Header məlumatı oxunmadı");
        }
        return View(model);
    }
}
