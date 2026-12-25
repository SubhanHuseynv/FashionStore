using Microsoft.EntityFrameworkCore;

namespace FashionStore.Data.Seed;

/// <summary>
/// Yalnız SeedKey-i dolu olan demo məlumatını silir. Sifarişi olan demo məhsul arxivlənir ki, sifariş tarixçəsi pozulmasın.
/// Admin məhsulunun istifadə etdiyi demo kateqoriya, rəng və ölçülər saxlanır.
/// </summary>
public class DemoCleaner
{
    private readonly ApplicationDbContext _db;

    public DemoCleaner(ApplicationDbContext db) => _db = db;

    public async Task<DemoCleanResult> RunAsync()
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        await SeedLock.AcquireAsync(_db);

        var products = await _db.Products.Where(p => p.SeedKey != null).ToListAsync();
        var orderedIds = (await _db.OrderItems.Where(i => i.Product.SeedKey != null).Select(i => i.ProductId).Distinct().ToListAsync()).ToHashSet();
        int removed = 0, archived = 0;
        foreach (var product in products)
        {
            if (!orderedIds.Contains(product.Id))
            {
                _db.Products.Remove(product); // variant, şəkil, səbət və istək sətirləri bazada cascade ilə gedir
                removed++;
            }
            else if (!product.IsDeleted)
            {
                product.IsDeleted = true;
                product.IsActive = false;
                archived++;
            }
        }
        await _db.SaveChangesAsync();

        _db.Categories.RemoveRange(await _db.Categories
            .Where(c => c.SeedKey != null && !c.Products.Any() && !c.SubCategories.Any()).ToListAsync());
        _db.Colors.RemoveRange(await _db.Colors
            .Where(c => c.SeedKey != null && !_db.ProductVariants.Any(v => v.ColorId == c.Id)).ToListAsync());
        _db.Sizes.RemoveRange(await _db.Sizes
            .Where(s => s.SeedKey != null && !_db.ProductVariants.Any(v => v.SizeId == s.Id)).ToListAsync());
        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
        return new DemoCleanResult(removed, archived);
    }
}

public record DemoCleanResult(int Removed, int Archived);
