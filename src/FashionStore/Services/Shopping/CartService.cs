using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using FashionStore.Services.Marketing;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Shopping;

/// <summary>
/// Səbət. Dəyişikliklər səbət sətrini kilidləyir, ona görə paralel kliklər sayı itirmir.
/// Səbət stoku saxlamır (rezerv etmir): son yoxlama sifariş yaradılanda olur.
/// </summary>
public class CartService
{
    public const int MaxQuantity = 10;
    public const int MaxLines = 50;

    private readonly ApplicationDbContext _db;

    public CartService(ApplicationDbContext db) => _db = db;

    private IQueryable<CartItem> Items(Shopper shopper) => shopper.UserId is { } userId
        ? _db.CartItems.Where(i => i.Cart.UserId == userId)
        : _db.CartItems.Where(i => i.Cart.GuestTokenHash == shopper.GuestTokenHash);

    public async Task<CartViewModel> GetAsync(Shopper? shopper, CancellationToken cancellationToken)
    {
        var freeFrom = await _db.StoreSettings.Select(s => s.FreeDeliveryThreshold).SingleOrDefaultAsync(cancellationToken);
        if (shopper == null) return new CartViewModel(Array.Empty<CartLine>(), freeFrom);

        var visible = _db.Products.Visible();
        var prices = _db.Products.WithPrices(_db);
        var rows = await Items(shopper).OrderBy(i => i.Id).Select(i => new
        {
            i.Quantity, i.ProductVariantId, i.ProductVariant.Product.Name, i.ProductVariant.Product.Slug,
            Price = prices.Where(p => p.Product.Id == i.ProductVariant.ProductId).Select(p => p.Price).Single(),
            Color = i.ProductVariant.Color.Name, Size = i.ProductVariant.Size.Name, i.ProductVariant.StockQuantity,
            Image = i.ProductVariant.Product.Images.Where(m => m.IsMain).Select(m => m.ImageUrl).FirstOrDefault(),
            VariantIsActive = i.ProductVariant.IsActive, HasPage = visible.Any(p => p.Id == i.ProductVariant.ProductId)
        }).ToListAsync(cancellationToken);

        return new CartViewModel(rows.Select(r =>
        {
            var isSold = r.HasPage && r.VariantIsActive;
            var max = isSold ? Math.Min(r.StockQuantity, MaxQuantity) : 0;
            var notice = !isSold ? "Bu məhsul artıq satışda deyil."
                : max == 0 ? "Bu ölçü stokda bitib."
                : r.Quantity > max ? $"Stokda yalnız {max} ədəd qalıb." : null;
            return new CartLine(r.ProductVariantId, r.Name, r.HasPage ? r.Slug : null, r.Color, r.Size, r.Price,
                r.Image == null ? null : ImageUrls.Sized(r.Image, 320), Math.Min(r.Quantity, max), max, notice);
        }).ToList(), freeFrom);
    }

    /// <summary>Header-dəki say: GetAsync(...).Count ilə eynidir, amma bir yüngül sorğudur.</summary>
    public async Task<int> CountAsync(Shopper shopper, CancellationToken cancellationToken)
    {
        var visible = _db.Products.Visible();
        return await Items(shopper).Where(i => i.ProductVariant.IsActive && visible.Any(p => p.Id == i.ProductVariant.ProductId))
            .SumAsync(i => i.Quantity < i.ProductVariant.StockQuantity ? i.Quantity : i.ProductVariant.StockQuantity, cancellationToken);
    }

    public async Task<CartChange> AddAsync(Shopper shopper, int variantId, int quantity)
    {
        if (quantity is < 1 or > MaxQuantity) return new CartChange(false, $"Say 1 ilə {MaxQuantity} arasında olmalıdır.");
        var stock = await GetSellableStockAsync(variantId);
        if (stock == 0) return new CartChange(false, "Bu ölçü artıq stokda yoxdur.");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var cart = await LockOrCreateAsync(shopper);
        var item = cart.Items.SingleOrDefault(i => i.ProductVariantId == variantId);
        if (item == null && cart.Items.Count >= MaxLines) return new CartChange(false, $"Səbətdə ən çoxu {MaxLines} fərqli məhsul ola bilər.");

        var max = Math.Min(stock, MaxQuantity);
        var existing = item?.Quantity ?? 0;
        var limit = stock < MaxQuantity ? $"Stokda yalnız {stock} ədəd var" : $"Bir ölçüdən ən çoxu {MaxQuantity} ədəd almaq olar";
        if (existing >= max) return new CartChange(false, $"{limit}, onlar artıq səbətinizdədir.");

        if (item == null) cart.Items.Add(item = new CartItem { ProductVariantId = variantId });
        item.Quantity = Math.Min(existing + quantity, max);
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new CartChange(true, existing + quantity > max ? $"{limit}, səbətdəki say {max} oldu." : null);
    }

    public async Task<CartChange> SetQuantityAsync(Shopper shopper, int variantId, int quantity)
    {
        if (quantity is < 1 or > MaxQuantity) return new CartChange(false, $"Say 1 ilə {MaxQuantity} arasında olmalıdır.");
        var stock = await GetSellableStockAsync(variantId);
        if (stock == 0) return new CartChange(false, "Bu ölçü artıq stokda yoxdur.");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var cart = await LockAsync(shopper);
        var item = cart?.Items.SingleOrDefault(i => i.ProductVariantId == variantId);
        if (item == null) return new CartChange(false, "Bu məhsul səbətinizdə yoxdur.");
        item.Quantity = Math.Min(quantity, stock);
        cart!.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new CartChange(true, quantity > stock ? $"Stokda yalnız {stock} ədəd var." : null);
    }

    public async Task RemoveAsync(Shopper shopper, int variantId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var cart = await LockAsync(shopper);
        var item = cart?.Items.SingleOrDefault(i => i.ProductVariantId == variantId);
        if (item == null) return;
        _db.CartItems.Remove(item);
        cart!.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <summary>
    /// Qonaq səbətini hesaba köçürür və silir; çağıranın tranzaksiyasında işləyir.
    /// Eyni variant hər iki səbətdədirsə, saylar toplanmır, böyüyü qalır.
    /// </summary>
    public async Task MergeAsync(string guestTokenHash, Guid userId)
    {
        var guest = await LockAsync(new Shopper(null, guestTokenHash));
        if (guest == null) return;
        if (guest.Items.Count > 0)
        {
            var cart = await LockOrCreateAsync(new Shopper(userId, null));
            foreach (var line in guest.Items.OrderBy(i => i.Id))
            {
                var item = cart.Items.SingleOrDefault(i => i.ProductVariantId == line.ProductVariantId);
                if (item != null) item.Quantity = Math.Max(item.Quantity, line.Quantity);
                else if (cart.Items.Count < MaxLines) cart.Items.Add(new CartItem { ProductVariantId = line.ProductVariantId, Quantity = line.Quantity });
            }
            cart.UpdatedAt = DateTime.UtcNow;
        }
        _db.Carts.Remove(guest);
        await _db.SaveChangesAsync();
    }

    private async Task<int> GetSellableStockAsync(int variantId) => await _db.Products.Visible().SelectMany(p => p.Variants)
        .Where(v => v.Id == variantId && v.IsActive).Select(v => v.StockQuantity).SingleOrDefaultAsync();

    /// <summary>Çağıranın tranzaksiyası bitənə qədər səbəti başqa sorğular dəyişə bilmir.</summary>
    public async Task<Cart?> LockAsync(Shopper shopper)
    {
        var cart = (await (shopper.UserId is { } userId
            ? _db.Carts.FromSqlInterpolated($"SELECT * FROM \"Carts\" WHERE \"UserId\" = {userId} FOR UPDATE")
            : _db.Carts.FromSqlInterpolated($"SELECT * FROM \"Carts\" WHERE \"GuestTokenHash\" = {shopper.GuestTokenHash} FOR UPDATE")).ToListAsync()).SingleOrDefault();
        if (cart != null) await _db.Entry(cart).Collection(c => c.Items).LoadAsync();
        return cart;
    }

    private async Task<Cart> LockOrCreateAsync(Shopper shopper)
    {
        var now = DateTime.UtcNow;
        // İlk iki klik paralel gəlsə, ikinci səbət yaranmır
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Carts\" (\"UserId\", \"GuestTokenHash\", \"CreatedAt\", \"UpdatedAt\") VALUES ({shopper.UserId}, {shopper.GuestTokenHash}, {now}, {now}) ON CONFLICT DO NOTHING");
        return (await LockAsync(shopper))!;
    }
}
