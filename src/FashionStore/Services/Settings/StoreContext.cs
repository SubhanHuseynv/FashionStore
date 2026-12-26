using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Settings;

public record DeliveryInfo(string Name, string? Description, decimal Price);

/// <summary>
/// Mağazanın adı, valyutası, əlaqə məlumatları və çatdırılma şərtləri: bütün səhifələrdə lazımdır, ona görə yaddaşda saxlanır.
/// Baza işləməyəndə son məlum (və ya ilkin) dəyərlər qalır, xəta səhifəsi yenə açılır. Pul hesablamaları buradan yox, bazadan aparılır.
/// </summary>
public class StoreContext
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30); // sayt bir neçə serverdə işləyəndə digərləri dəyişikliyi bu müddətdə görür
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<StoreContext> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private volatile Snapshot _current = new(new StoreSettings { StoreName = StoreSettings.DefaultName }, Array.Empty<DeliveryInfo>());
    private long _refreshAt; // Environment.TickCount64
    private volatile bool _isLoaded;

    public StoreContext(IServiceScopeFactory scopes, ILogger<StoreContext> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    private record Snapshot(StoreSettings Settings, IReadOnlyList<DeliveryInfo> Delivery);

    public StoreSettings Settings => _current.Settings;
    public string Name => Settings.StoreName;
    public string Currency => Settings.Currency;
    public IReadOnlyList<DeliveryInfo> Delivery => _current.Delivery;

    public string Money(decimal amount) => DisplayText.Money(amount, Currency);

    /// <summary>Müştəriyə göstərilən şərtlər: "Kuryer, Bakı (1–2 iş günü): 5,00 AZN. ..."</summary>
    public string DeliveryText => string.Join(" ", Delivery
        .Select(m => $"{m.Name}{(m.Description == null ? "" : $" ({m.Description})")}: {(m.Price == 0 ? "pulsuz" : Money(m.Price))}.").Append(FreeDeliveryText));

    /// <summary>Hədd yoxdursa null.</summary>
    public string? FreeDeliveryText => Settings.FreeDeliveryThreshold is { } from ? $"Səbət {Money(from)} və ondan çox olanda çatdırılma pulsuzdur." : null;

    /// <summary>Hər sorğunun əvvəlində çağırılır; adətən dərhal qayıdır.</summary>
    public async Task EnsureFreshAsync()
    {
        if (Environment.TickCount64 < Volatile.Read(ref _refreshAt)) return;
        // İlk yükləməni hamı gözləyir, sonrakıları bir sorğu edir, qalanları köhnə dəyərlə davam edir
        if (!await _lock.WaitAsync(_isLoaded ? TimeSpan.Zero : Timeout.InfiniteTimeSpan)) return;
        try
        {
            if (Environment.TickCount64 >= Volatile.Read(ref _refreshAt)) await LoadAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Admin ayarları yadda saxlayandan sonra.</summary>
    public async Task ReloadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await LoadAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task LoadAsync()
    {
        var next = RetryDelay;
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var settings = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync() ?? new StoreSettings { StoreName = StoreSettings.DefaultName };
            var delivery = await db.DeliveryMethods.Where(m => m.IsActive && m.Cities.Any(c => c.IsActive)).OrderBy(m => m.DisplayOrder).ThenBy(m => m.Id)
                .Select(m => new DeliveryInfo(m.Name, m.Description, m.Price)).ToListAsync();
            _current = new Snapshot(settings, delivery);
            next = Lifetime;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Mağaza ayarları oxunmadı");
        }
        _isLoaded = true;
        Volatile.Write(ref _refreshAt, Environment.TickCount64 + (long)next.TotalMilliseconds);
    }
}
