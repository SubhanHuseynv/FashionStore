using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Services.Catalog;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Shopping;

public class WishlistService
{
    public const int MaxItems = 200;

    private readonly ApplicationDbContext _db;

    public WishlistService(ApplicationDbContext db) => _db = db;

    private IQueryable<WishlistItem> Items(Shopper shopper) => shopper.UserId is { } userId
        ? _db.WishlistItems.Where(i => i.Wishlist.UserId == userId)
        : _db.WishlistItems.Where(i => i.Wishlist.GuestTokenHash == shopper.GuestTokenHash);

    /// <summary>Satışda olan məhsullar, ən son əlavə olunan birinci. Gizlədilmiş məhsul siyahıda qalır və yenidən satışa çıxanda görünür.</summary>
    public async Task<int[]> GetIdsAsync(Shopper? shopper, CancellationToken cancellationToken)
    {
        if (shopper == null) return Array.Empty<int>();
        var visible = _db.Products.Visible();
        return await Items(shopper).Where(i => visible.Any(p => p.Id == i.ProductId)).OrderByDescending(i => i.Id).Select(i => i.ProductId).ToArrayAsync(cancellationToken);
    }

    /// <summary>Uğursuzdursa səbəbi, əks halda null qaytarır. Təkrar əlavə xəta deyil.</summary>
    public async Task<string?> AddAsync(Shopper shopper, int productId)
    {
        if (!await _db.Products.Visible().AnyAsync(p => p.Id == productId)) return "Bu məhsul artıq satışda deyil.";
        if (await Items(shopper).CountAsync() >= MaxItems) return $"Siyahıda ən çoxu {MaxItems} məhsul ola bilər.";

        var now = DateTime.UtcNow;
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var id = await GetOrCreateAsync(shopper, now);
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"WishlistItems\" (\"WishlistId\", \"ProductId\", \"CreatedAt\") VALUES ({id}, {productId}, {now}) ON CONFLICT DO NOTHING");
        await transaction.CommitAsync();
        return null;
    }

    public async Task RemoveAsync(Shopper shopper, int productId)
    {
        _db.WishlistItems.RemoveRange(await Items(shopper).Where(i => i.ProductId == productId).ToListAsync());
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear(); // paralel sorğu artıq silib
        }
    }

    /// <summary>Qonaq siyahısını hesaba köçürür və silir; çağıranın tranzaksiyasında işləyir.</summary>
    public async Task MergeAsync(string guestTokenHash, Guid userId)
    {
        if (!await _db.Wishlists.AnyAsync(w => w.GuestTokenHash == guestTokenHash)) return;
        var id = await GetOrCreateAsync(new Shopper(userId, null), DateTime.UtcNow);
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO ""WishlistItems"" (""WishlistId"", ""ProductId"", ""CreatedAt"")
            SELECT {id}, i.""ProductId"", i.""CreatedAt"" FROM ""WishlistItems"" i JOIN ""Wishlists"" w ON w.""Id"" = i.""WishlistId""
            WHERE w.""GuestTokenHash"" = {guestTokenHash} ORDER BY i.""Id""
            LIMIT greatest(0, {MaxItems} - (SELECT count(*) FROM ""WishlistItems"" WHERE ""WishlistId"" = {id})) ON CONFLICT DO NOTHING");
        await _db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Wishlists\" WHERE \"GuestTokenHash\" = {guestTokenHash}");
    }

    private async Task<int> GetOrCreateAsync(Shopper shopper, DateTime now)
    {
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Wishlists\" (\"UserId\", \"GuestTokenHash\", \"CreatedAt\", \"UpdatedAt\") VALUES ({shopper.UserId}, {shopper.GuestTokenHash}, {now}, {now}) ON CONFLICT DO NOTHING");
        var list = shopper.UserId is { } userId
            ? _db.Wishlists.FromSqlInterpolated($"UPDATE \"Wishlists\" SET \"UpdatedAt\" = {now} WHERE \"UserId\" = {userId} RETURNING *")
            : _db.Wishlists.FromSqlInterpolated($"UPDATE \"Wishlists\" SET \"UpdatedAt\" = {now} WHERE \"GuestTokenHash\" = {shopper.GuestTokenHash} RETURNING *");
        return (await list.AsNoTracking().ToListAsync()).Single().Id;
    }
}
