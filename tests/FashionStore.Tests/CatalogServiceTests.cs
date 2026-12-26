using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Services.Catalog;
using FashionStore.Services.Images;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FashionStore.Tests;

public class CatalogServiceTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;
    private readonly TestApp.FakeImageStorage _storage = new();

    public CatalogServiceTests(DatabaseFixture database) => _database = database;

    private ImageUploader Uploader => new(_storage, NullLogger<ImageUploader>.Instance);
    private ProductService Products(ApplicationDbContext db) => new(db, new CategoryService(db, Uploader), Uploader);
    private ProductImageService Images(ApplicationDbContext db) => new(db, Uploader);

    private static string Unique => Guid.NewGuid().ToString("N")[..8];

    internal static IFormFile Jpeg(int size = 100)
    {
        var bytes = new byte[size];
        new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }.CopyTo(bytes, 0);
        return new FormFile(new MemoryStream(bytes), 0, size, "files", "../../a.exe");
    }

    private async Task<Product> AddProductAsync()
    {
        await using var db = _database.CreateContext();
        var key = Unique;
        return await TestData.AddAdminProductAsync(db, new Category { Name = key, Slug = key }, new Size { Name = key }, new Color { Name = key, Slug = key, HexCode = "#000000" }, key);
    }

    private async Task<ApplicationUser> AddUserAsync()
    {
        await using var db = _database.CreateContext();
        var user = new ApplicationUser { UserName = Unique, FullName = "Admin", CreatedAt = DateTime.UtcNow };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<List<ProductImage>> ImagesOfAsync(int productId)
    {
        await using var db = _database.CreateContext();
        return await db.ProductImages.AsNoTracking().Where(i => i.ProductId == productId).OrderBy(i => i.DisplayOrder).ToListAsync();
    }

    [DatabaseFact]
    public async Task Images_keep_order_and_exactly_one_main()
    {
        var product = await AddProductAsync();
        await using var db = _database.CreateContext();
        var service = Images(db);
        Assert.True((await service.AddAsync(product.Id, new[] { Jpeg(), Jpeg(), Jpeg() }, default)).Succeeded);
        var images = await ImagesOfAsync(product.Id);
        Assert.Equal(new[] { true, false, false }, images.Select(i => i.IsMain));
        Assert.All(images, i => Assert.EndsWith(".jpg", i.PublicId));

        Assert.True((await service.SetMainAsync(product.Id, images[2].Id)).Succeeded);
        Assert.True((await service.MoveAsync(product.Id, images[2].Id, -1)).Succeeded);
        Assert.Equal(new[] { images[0].Id, images[2].Id, images[1].Id }, (await ImagesOfAsync(product.Id)).Select(i => i.Id));

        Assert.True((await service.UpdateAsync(product.Id, images[2].Id, new ProductImageForm { AltText = "Arxadan", File = Jpeg() }, default)).Succeeded);
        var replaced = (await ImagesOfAsync(product.Id))[1];
        Assert.True(replaced.IsMain && replaced.AltText == "Arxadan" && replaced.PublicId != images[2].PublicId);
        Assert.False(_storage.Files.ContainsKey(images[2].PublicId!));

        Assert.True((await service.DeleteAsync(product.Id, images[2].Id)).Succeeded);
        var left = await ImagesOfAsync(product.Id);
        Assert.Equal(new[] { true, false }, left.Select(i => i.IsMain));
        Assert.Equal(new[] { 0, 1 }, left.Select(i => i.DisplayOrder));
        Assert.Equal(left.Select(i => i.PublicId).OrderBy(x => x), _storage.Files.Keys.OrderBy(x => x));

        var other = await AddProductAsync(); // başqa məhsulun ünvanı ilə şəklə toxunmaq olmaz
        Assert.False((await service.DeleteAsync(other.Id, left[0].Id)).Succeeded);
        Assert.False((await service.UpdateAsync(other.Id, left[0].Id, new ProductImageForm(), default)).Succeeded);
    }

    [DatabaseFact]
    public async Task Rejected_upload_leaves_no_files()
    {
        var product = await AddProductAsync();
        await using var db = _database.CreateContext();
        var service = Images(db);
        var fake = new FormFile(new MemoryStream(new byte[50]), 0, 50, "files", "photo.jpg");

        Assert.False((await service.AddAsync(product.Id, new[] { Jpeg(), fake }, default)).Succeeded);
        Assert.False((await service.AddAsync(product.Id, new[] { Jpeg(5 * 1024 * 1024 + 1) }, default)).Succeeded);
        Assert.False((await service.AddAsync(product.Id, Array.Empty<IFormFile>(), default)).Succeeded);
        _storage.FailAfter = 1;
        Assert.False((await service.AddAsync(product.Id, new[] { Jpeg(), Jpeg() }, default)).Succeeded);
        _storage.FailAfter = int.MaxValue;
        Assert.Empty(_storage.Files);

        Assert.True((await service.AddAsync(product.Id, Enumerable.Range(0, 10).Select(_ => Jpeg()).ToList(), default)).Succeeded);
        Assert.False((await service.AddAsync(product.Id, new[] { Jpeg(), Jpeg(), Jpeg() }, default)).Succeeded); // 12-dən çox
        Assert.Equal(10, _storage.Files.Count);
    }

    [DatabaseFact]
    public async Task Parallel_uploads_keep_one_main_image()
    {
        var product = await AddProductAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var db = _database.CreateContext();
            return await Images(db).AddAsync(product.Id, new[] { Jpeg() }, default);
        }));
        Assert.All(results, r => Assert.True(r.Succeeded));
        var images = await ImagesOfAsync(product.Id);
        Assert.Single(images, i => i.IsMain);
        Assert.Equal(new[] { 0, 1, 2, 3 }, images.Select(i => i.DisplayOrder));
    }

    [DatabaseFact]
    public async Task Stock_changes_are_atomic_and_recorded()
    {
        var product = await AddProductAsync();
        var user = await AddUserAsync();
        var variantId = product.Variants[0].Id; // 3 ədəd
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var db = _database.CreateContext();
            return await new StockService(db).AdjustAsync(variantId, -1, "Zədəli", user.Id);
        }));
        Assert.Equal(3, results.Count(r => r.Succeeded));

        await using var context = _database.CreateContext();
        Assert.True((await new StockService(context).AdjustAsync(variantId, 7, null, user.Id)).Succeeded);
        Assert.False((await new StockService(context).AdjustAsync(variantId, int.MaxValue, null, user.Id)).Succeeded);
        var details = await new StockService(context).GetDetailsAsync(variantId, default);
        Assert.Equal(7, details!.StockQuantity);
        Assert.Equal(new[] { 7, 0, 1, 2 }, details.History.Select(h => h.StockAfter));
        Assert.All(details.History, h => Assert.Equal("Admin", h.UserName));
    }

    [DatabaseFact]
    public async Task Second_admin_does_not_overwrite_the_first()
    {
        var product = await AddProductAsync();
        await using var firstDb = _database.CreateContext();
        await using var secondDb = _database.CreateContext();
        var first = (await Products(firstDb).GetAsync(product.Id, default))!.Form;
        var second = (await Products(secondDb).GetAsync(product.Id, default))!.Form;
        first.Price = 70;
        second.Name = "Başqa ad";
        var admin = new ApplicationUser { UserName = Guid.NewGuid().ToString("N"), FullName = "Admin", CreatedAt = DateTime.UtcNow };
        firstDb.Users.Add(admin);
        await firstDb.SaveChangesAsync();
        Assert.True((await Products(firstDb).UpdateAsync(first, admin.Id, default)).Succeeded);
        Assert.False((await Products(secondDb).UpdateAsync(second, admin.Id, default)).Succeeded);
        await using var db = _database.CreateContext();
        var saved = await db.Products.SingleAsync(p => p.Id == product.Id);
        Assert.Equal((70m, "Admin məhsulu"), (saved.Price, saved.Name));
    }

    [DatabaseFact]
    public async Task Slugs_stay_unique()
    {
        var product = await AddProductAsync();
        await using var db = _database.CreateContext();
        ProductForm Form(string? slug) => new() { Name = "Qırmızı don " + product.Slug, Slug = slug, Description = "d", Price = 5, CategoryId = product.CategoryId, Gender = Gender.Women };
        var (_, firstId) = await Products(db).CreateAsync(Form(null), default);
        var (_, secondId) = await Products(db).CreateAsync(Form(null), default);
        var slugs = await db.Products.Where(p => p.Id == firstId || p.Id == secondId).OrderBy(p => p.Id).Select(p => p.Slug).ToListAsync();
        Assert.Equal(new[] { "qirmizi-don-" + product.Slug, $"qirmizi-don-{product.Slug}-2" }, slugs);
        await using var clean = _database.CreateContext();
        Assert.Equal("Slug", (await Products(clean).CreateAsync(Form(product.Slug), default)).Result.Field);
    }

    [DatabaseFact]
    public async Task Ordered_product_and_variant_cannot_be_deleted()
    {
        var product = await AddProductAsync();
        var user = await AddUserAsync();
        await using (var db = _database.CreateContext()) await TestData.AddOrderAsync(db, product.Variants[0].Id);
        await using (var db = _database.CreateContext()) Assert.False((await Products(db).DeleteVariantAsync(product.Id, product.Variants[0].Id)).Succeeded);
        await using (var db = _database.CreateContext()) Assert.False((await Products(db).DeletePermanentlyAsync(product.Id, user.Id, "admin")).Succeeded); // arxivdə deyil
        await using (var db = _database.CreateContext()) Assert.True((await Products(db).SetArchivedAsync(product.Id, true)).Succeeded);
        await using (var db = _database.CreateContext()) Assert.False((await Products(db).DeletePermanentlyAsync(product.Id, user.Id, "admin")).Succeeded);

        var unused = await AddProductAsync();
        await using (var db = _database.CreateContext()) await Images(db).AddAsync(unused.Id, new[] { Jpeg() }, default);
        await using (var db = _database.CreateContext()) await Products(db).SetArchivedAsync(unused.Id, true);
        await using (var db = _database.CreateContext()) Assert.True((await Products(db).DeletePermanentlyAsync(unused.Id, user.Id, "admin")).Succeeded);
        Assert.Empty(_storage.Files);

        await using var check = _database.CreateContext();
        Assert.True(await check.Products.AnyAsync(p => p.Id == product.Id));
        Assert.False(await check.Products.AnyAsync(p => p.Id == unused.Id));
        var audit = await check.AuditLogs.SingleAsync(a => a.Action == "ProductDeleted" && a.UserId == user.Id);
        Assert.Contains("Admin məhsulu", audit.Details);
    }

    [DatabaseFact]
    public async Task Category_tree_rules()
    {
        await using var db = _database.CreateContext();
        var service = new CategoryService(db, Uploader);
        var name = Unique;
        Assert.True((await service.SaveAsync(new CategoryForm { Name = "Üst " + name, Image = Jpeg() }, default)).Succeeded);
        var parent = await db.Categories.SingleAsync(c => c.Slug == "ust-" + name);
        Assert.True((await service.SaveAsync(new CategoryForm { Name = "Alt " + name, ParentCategoryId = parent.Id }, default)).Succeeded);
        var child = await db.Categories.SingleAsync(c => c.Slug == "alt-" + name);

        Assert.False((await service.SaveAsync(new CategoryForm { Name = "Üçüncü", ParentCategoryId = child.Id }, default)).Succeeded);
        Assert.False((await service.SaveAsync(new CategoryForm { Id = parent.Id, Name = "Üst", ParentCategoryId = parent.Id }, default)).Succeeded);
        Assert.False((await service.SaveAsync(new CategoryForm { Id = parent.Id, Name = "Üst", ParentCategoryId = child.Id }, default)).Succeeded);
        Assert.Equal("Slug", (await service.SaveAsync(new CategoryForm { Name = "x", Slug = parent.Slug }, default)).Field);

        await using (var other = _database.CreateContext()) Assert.False((await new CategoryService(other, Uploader).DeleteAsync(parent.Id)).Succeeded);
        Assert.Single(_storage.Files);
        Assert.True((await service.DeleteAsync(child.Id)).Succeeded);
        Assert.True((await service.DeleteAsync(parent.Id)).Succeeded);
        Assert.Empty(_storage.Files);
    }

    [DatabaseFact]
    public async Task Product_search_uses_name_sku_and_status()
    {
        var product = await AddProductAsync();
        await using var db = _database.CreateContext();
        var service = Products(db);
        async Task<int> CountAsync(ProductFilter filter) => (await service.GetListAsync(filter, default)).Rows.Items.Count(p => p.Id == product.Id);
        Assert.Equal(1, await CountAsync(new ProductFilter { Q = "adm-" + product.Slug }));
        Assert.Equal(1, await CountAsync(new ProductFilter { Q = "MƏHSULU", Category = product.CategoryId }));
        Assert.Equal(0, await CountAsync(new ProductFilter { Q = "%" }));
        Assert.Equal(0, await CountAsync(new ProductFilter { Category = product.CategoryId, Status = ProductFilter.Archived }));
        Assert.Equal(1, await CountAsync(new ProductFilter { Category = product.CategoryId, Page = 9999 }));
        Assert.Equal(1, (await new StockService(db).GetListAsync(new StockFilter { Q = "adm-" + product.Slug, Status = StockFilter.Low }, default)).Rows.Total);
    }
}
