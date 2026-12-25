using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Data.Seed;

/// <summary>
/// 40 demo məhsulu əlavə edir. Yalnız çatışmayanları yaradır: mövcud məhsul, admin onu dəyişmiş olsa belə, yenilənmir.
/// Admin eyni adlı kateqoriya, rəng və ya ölçü yaradıbsa, ondan istifadə olunur, amma sətir dəyişdirilmir.
/// </summary>
public class DemoSeeder
{
    private readonly ApplicationDbContext _db;

    public DemoSeeder(ApplicationDbContext db) => _db = db;

    public async Task<DemoSeedResult> RunAsync()
    {
        var catalog = DemoCatalog.Load();
        await using var transaction = await _db.Database.BeginTransactionAsync();
        await SeedLock.AcquireAsync(_db);

        var categories = await EnsureCategoriesAsync(catalog.Categories);
        var colors = await EnsureColorsAsync(catalog.Colors);
        var sizes = await EnsureSizesAsync(catalog.Sizes);

        var existing = await _db.Products.Where(p => p.SeedKey != null).ToDictionaryAsync(p => p.SeedKey!);
        var usedSlugs = (await _db.Products.Select(p => p.Slug).ToListAsync()).ToHashSet();
        var now = DateTime.UtcNow;
        int added = 0, restored = 0;

        for (var i = 0; i < catalog.Products.Count; i++)
        {
            var demo = catalog.Products[i];
            if (existing.TryGetValue(demo.Key, out var product))
            {
                if (!product.IsDeleted) continue;
                // Sifarişi olduğu üçün təmizləmədə silinməyib, arxivlənib
                product.IsDeleted = false;
                product.IsActive = true;
                restored++;
                continue;
            }

            var slug = usedSlugs.Contains(demo.Slug) ? $"{demo.Slug}-{demo.Key}" : demo.Slug;
            usedSlugs.Add(slug);
            _db.Products.Add(Create(demo, i, slug, categories[demo.Category], colors, sizes, now));
            added++;
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new DemoSeedResult(added, restored, catalog.Products.Count - added - restored);
    }

    private Product Create(DemoProduct demo, int index, string slug, Category category,
        IReadOnlyDictionary<string, Color> colors, IReadOnlyDictionary<string, Size> sizes, DateTime now)
    {
        var product = new Product
        {
            SeedKey = demo.Key,
            Name = demo.Name,
            Slug = slug,
            Description = demo.Description,
            Price = demo.Price,
            OldPrice = demo.OldPrice,
            Category = category,
            Gender = demo.Gender == "women" ? Gender.Women : Gender.Men,
            IsNew = demo.IsNew,
            IsFeatured = demo.IsFeatured,
            // Yenilər son üç həftədə, qalanları 2–6 ay əvvəl əlavə olunmuş kimi görünür
            CreatedAt = now.AddDays(demo.IsNew ? -(index % 20) - 1 : -60 - index * 3)
        };

        product.Images.AddRange(demo.Images.Select((url, i) => new ProductImage
        {
            ImageUrl = url,
            AltText = $"{demo.Name}, şəkil {i + 1}",
            IsMain = i == 0,
            DisplayOrder = i
        }));

        var number = demo.Key[^3..];
        foreach (var color in demo.Colors)
        {
            foreach (var size in demo.Sizes)
            {
                var variant = new ProductVariant
                {
                    Color = colors[color],
                    Size = sizes[size],
                    Sku = $"DEMO-{number}-{color.ToUpperInvariant()}-{size}",
                    StockQuantity = StockFor(index, demo.Colors.IndexOf(color), demo.Sizes.IndexOf(size), demo.Sizes.Count)
                };
                product.Variants.Add(variant);
                if (variant.StockQuantity == 0) continue;
                _db.StockMovements.Add(new StockMovement
                {
                    ProductVariant = variant,
                    Type = StockMovementType.Initial,
                    QuantityChange = variant.StockQuantity,
                    StockAfter = variant.StockQuantity,
                    Note = "Demo məlumatı",
                    CreatedAt = product.CreatedAt
                });
            }
        }
        return product;
    }

    /// <summary>Təkrarlanan nəticə: orta ölçülər daha çox, bəzi variantlar az qalıb və ya bitib.</summary>
    private static int StockFor(int product, int color, int size, int sizeCount)
    {
        var pattern = (product * 7 + color * 5 + size * 3) % 11;
        if (pattern == 0) return 0;
        if (pattern == 1) return 2;
        var isMiddle = size > 0 && size < sizeCount - 1;
        return (isMiddle ? 12 : 6) + pattern;
    }

    private async Task<Dictionary<string, Category>> EnsureCategoriesAsync(List<DemoCategory> items)
    {
        var all = await _db.Categories.ToListAsync();
        var result = new Dictionary<string, Category>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var slug = SlugHelper.Create(item.Name);
            var entity = all.Find(c => c.SeedKey == item.Key) ?? all.Find(c => c.Slug == slug);
            if (entity == null)
            {
                entity = new Category { SeedKey = item.Key, Name = item.Name, Slug = slug, DisplayOrder = i };
                _db.Categories.Add(entity);
            }
            result[item.Key] = entity;
        }
        return result;
    }

    private async Task<Dictionary<string, Color>> EnsureColorsAsync(List<DemoColor> items)
    {
        var all = await _db.Colors.ToListAsync();
        var result = new Dictionary<string, Color>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var slug = SlugHelper.Create(item.Name);
            var entity = all.Find(c => c.SeedKey == item.Key) ?? all.Find(c => c.Slug == slug);
            if (entity == null)
            {
                entity = new Color { SeedKey = item.Key, Name = item.Name, Slug = slug, HexCode = item.Hex, DisplayOrder = i };
                _db.Colors.Add(entity);
            }
            result[item.Key] = entity;
        }
        return result;
    }

    private async Task<Dictionary<string, Size>> EnsureSizesAsync(List<string> names)
    {
        var all = await _db.Sizes.ToListAsync();
        var result = new Dictionary<string, Size>();
        for (var i = 0; i < names.Count; i++)
        {
            var name = names[i];
            var entity = all.Find(s => s.SeedKey == name) ?? all.Find(s => s.Name == name);
            if (entity == null)
            {
                entity = new Size { SeedKey = name, Name = name, DisplayOrder = i };
                _db.Sizes.Add(entity);
            }
            result[name] = entity;
        }
        return result;
    }
}

public record DemoSeedResult(int Added, int Restored, int Unchanged);
