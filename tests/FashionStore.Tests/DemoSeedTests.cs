using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Tests;

public class DemoSeedTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public DemoSeedTests(DatabaseFixture database) => _database = database;

    private async Task<DemoSeedResult> SeedAsync()
    {
        await using var db = _database.CreateContext();
        return await new DemoSeeder(db).RunAsync();
    }

    private async Task<DemoCleanResult> CleanAsync()
    {
        await using var db = _database.CreateContext();
        return await new DemoCleaner(db).RunAsync();
    }

    // Addımlar bir-birinin nəticəsinə söykənir, ona görə bir ssenaridir
    [DatabaseFact]
    public async Task Seed_and_clean_lifecycle_only_touches_demo_data()
    {
        // Admin demo ilə eyni slug-lı kateqoriya və məhsulu əvvəlcədən yaradıb
        int adminId;
        await using (var db = _database.CreateContext())
        {
            var category = new Category { Name = "Donlar", Slug = "donlar", Description = "Adminin mətni" };
            var size = new Size { Name = "M", DisplayOrder = 77 };
            var color = new Color { Name = "Bənövşəyi", Slug = "benovseyi", HexCode = "#800080" };
            adminId = (await TestData.AddAdminProductAsync(db, category, size, color, "qolsuz-ketan-don")).Id;
        }

        Assert.Equal(new DemoSeedResult(40, 0, 0), await SeedAsync());
        Assert.Equal(new DemoSeedResult(0, 0, 40), await SeedAsync());

        int orderedProductId;
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(41, await db.Products.CountAsync());
            Assert.Equal(389, await db.ProductVariants.CountAsync(v => v.Sku.StartsWith("DEMO-")));
            Assert.Equal(40, await db.ProductImages.CountAsync(i => i.IsMain));
            Assert.True(await db.ProductVariants.AnyAsync(v => v.StockQuantity == 0));
            // Hər variantın stoku tarixçəsi ilə üst-üstə düşür
            Assert.False(await db.ProductVariants.AnyAsync(v => v.Sku.StartsWith("DEMO-")
                && v.StockQuantity != db.StockMovements.Where(m => m.ProductVariantId == v.Id).Sum(m => m.QuantityChange)));
            // Adminin kateqoriyası işlədilir, amma dəyişmir
            var donlar = await db.Categories.Include(c => c.Products).SingleAsync(c => c.Slug == "donlar");
            Assert.Equal("Adminin mətni", donlar.Description);
            Assert.Null(donlar.SeedKey);
            Assert.Equal(5, donlar.Products.Count);

            // Adminin demo məhsulda etdiyi dəyişiklik təkrar seed-də qalır
            var edited = await db.Products.SingleAsync(p => p.SeedKey == "product-002");
            edited.Price = 33.50m;
            await db.SaveChangesAsync();

            var variant = await db.ProductVariants.FirstAsync(v => v.Product.SeedKey == "product-001" && v.StockQuantity > 0);
            orderedProductId = variant.ProductId;
            await TestData.AddOrderAsync(db, variant.Id);
        }
        await SeedAsync();
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(33.50m, (await db.Products.SingleAsync(p => p.SeedKey == "product-002")).Price);
        }

        Assert.Equal(new DemoCleanResult(39, 1), await CleanAsync());
        Assert.Equal(new DemoCleanResult(0, 0), await CleanAsync());

        await using (var db = _database.CreateContext())
        {
            var admin = await db.Products.Include(p => p.Variants).Include(p => p.Category).SingleAsync(p => p.Id == adminId);
            Assert.True(admin.IsActive && !admin.IsDeleted);
            Assert.Equal("qolsuz-ketan-don", admin.Slug);
            Assert.Equal(3, admin.Variants.Single().StockQuantity);
            Assert.Equal("donlar", admin.Category.Slug);
            Assert.Equal(2, await db.Products.CountAsync());
            Assert.True((await db.Products.SingleAsync(p => p.Id == orderedProductId)).IsDeleted);
            Assert.Equal(1, await db.OrderItems.CountAsync());
        }

        // Təmizlədikdən sonra yenidən qurmaq olur, arxivdəki məhsul dublikat yaratmır
        Assert.Equal(new DemoSeedResult(39, 1, 0), await SeedAsync());
    }
}
