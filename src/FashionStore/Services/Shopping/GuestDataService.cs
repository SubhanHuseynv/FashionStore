using FashionStore.Data;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Shopping;

/// <summary>Qonağın səbəti və istək siyahısı: girişdə hesaba köçürülür, müddəti bitəndə silinir.</summary>
public class GuestDataService
{
    private readonly ApplicationDbContext _db;
    private readonly CartService _cart;
    private readonly WishlistService _wishlist;
    private readonly ShopperIdentity _identity;
    private readonly ILogger<GuestDataService> _logger;

    public GuestDataService(ApplicationDbContext db, CartService cart, WishlistService wishlist, ShopperIdentity identity, ILogger<GuestDataService> logger)
    {
        _db = db;
        _cart = cart;
        _wishlist = wishlist;
        _identity = identity;
        _logger = logger;
    }

    /// <summary>Uğurlu girişdən sonra çağırılır. Köçürmə alınmasa giriş pozulmur, cookie qalır və növbəti girişdə təkrar cəhd olunur.</summary>
    public async Task MoveToAccountAsync(Guid userId)
    {
        if (_identity.GuestTokenHash is not { } hash) return;
        try
        {
            _db.ChangeTracker.Clear();
            await using var transaction = await _db.Database.BeginTransactionAsync();
            await _cart.MergeAsync(hash, userId);
            await _wishlist.MergeAsync(hash, userId);
            await transaction.CommitAsync();
            _identity.ForgetGuest();
        }
        catch (Exception exception)
        {
            _db.ChangeTracker.Clear();
            _logger.LogError(exception, "Qonaq səbəti hesaba köçürülmədi");
        }
    }

    /// <summary>Cookie-si artıq bitmiş qonaqların məlumatı. İstifadəçi səbətlərinə toxunmur.</summary>
    public static async Task<int> DeleteExpiredAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var before = DateTime.UtcNow - ShopperIdentity.GuestLifetime - TimeSpan.FromDays(1);
        return await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Carts\" WHERE \"UserId\" IS NULL AND \"UpdatedAt\" < {before}", cancellationToken)
            + await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Wishlists\" WHERE \"UserId\" IS NULL AND \"UpdatedAt\" < {before}", cancellationToken);
    }
}

/// <summary>Gündə bir dəfə köhnə qonaq səbətlərini və təsdiqlənməmiş qeydiyyatları silir.</summary>
public class GuestDataCleaner : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<GuestDataCleaner> _logger;

    public GuestDataCleaner(IServiceScopeFactory scopes, ILogger<GuestDataCleaner> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var wait = TimeSpan.FromMinutes(5); // saytın açılışını yükləmir
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(wait, stoppingToken);
                wait = TimeSpan.FromDays(1);
                await using var scope = _scopes.CreateAsyncScope();
                var count = await GuestDataService.DeleteExpiredAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), stoppingToken);
                if (count > 0) _logger.LogInformation("Müddəti bitmiş {Count} qonaq səbəti və istək siyahısı silindi", count);
                var accounts = await AccountService.DeleteUnconfirmedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), stoppingToken);
                if (accounts > 0) _logger.LogInformation("Təsdiqlənməmiş {Count} qeydiyyat silindi", accounts);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return; // sayt dayanır, bu xəta deyil
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Köhnə qonaq səbətləri silinmədi");
            }
        }
    }
}
