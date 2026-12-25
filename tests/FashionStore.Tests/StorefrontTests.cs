using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Tests;

/// <summary>Kiçik, tam məlum kataloqda müştərinin gördükləri. Hər test öz bazasında işləyir, çünki kataloqu dəyişir.</summary>
public class StorefrontTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database = new();
    private int _created;

    public Task InitializeAsync() => _database.InitializeAsync();
    public Task DisposeAsync() => _database.DisposeAsync();

    private Product Product(Category category, string name, decimal price, Gender gender, params (Size Size, Color Color, int Stock)[] variants)
    {
        var number = ++_created;
        var product = new Product
        {
            Name = name, Slug = SlugHelper.Create(name), Description = "Təsvir", Price = price, Category = category, Gender = gender,
            IsActive = true, CreatedAt = new DateTime(2026, 1, number, 0, 0, 0, DateTimeKind.Utc)
        };
        product.Images.Add(new ProductImage { ImageUrl = "/images/placeholder.svg", IsMain = true });
        foreach (var (size, color, stock) in variants)
            product.Variants.Add(new ProductVariant { Size = size, Color = color, StockQuantity = stock, Sku = $"S{number}-{size.Name}-{color.Slug}" });
        return product;
    }

    /// <summary>Köhnədən yeniyə: Ağ köynək 50 (M ağ 3, L qara 2), Qara palto 200/250 endirim (L qara 1), Yay donu 80 yeni (M ağ 0), Kişi cinsi 90 (M qara 5).</summary>
    private async Task<ApplicationDbContext> SeedAsync()
    {
        var db = _database.CreateContext();
        var (m, l) = (new Size { Name = "M", DisplayOrder = 1 }, new Size { Name = "L", DisplayOrder = 2 });
        var white = new Color { Name = "Ağ", Slug = "ag", HexCode = "#ffffff", DisplayOrder = 1 };
        var black = new Color { Name = "Qara", Slug = "qara", HexCode = "#000000", DisplayOrder = 2 };
        var clothes = new Category { Name = "Üst geyim", Slug = "ust-geyim", DisplayOrder = 1 };
        var shirts = new Category { Name = "Köynəklər", Slug = "koynekler", ParentCategory = clothes };
        var dresses = new Category { Name = "Donlar", Slug = "donlar", DisplayOrder = 2 };
        var shirt = Product(shirts, "Pambıq köynək", 50, Gender.Women, (m, white, 3), (l, black, 2));
        var coat = Product(clothes, "Yun palto", 200, Gender.Women, (l, black, 1));
        coat.OldPrice = 250;
        var dress = Product(dresses, "Yay donu", 80, Gender.Women, (m, white, 0));
        dress.IsNew = true;
        db.Products.AddRange(shirt, coat, dress, Product(clothes, "Cins gödəkçə", 90, Gender.Men, (m, black, 5)));
        await db.SaveChangesAsync();
        return db;
    }

    private static async Task<string> NamesAsync(ApplicationDbContext db, ShopQuery query) =>
        string.Join(", ", (await new CatalogService(db).SearchAsync(query, default)).Products.Items.Select(p => p.Name));

    [DatabaseFact]
    public async Task Filters_and_sorting_work_together()
    {
        await using var db = await SeedAsync();
        Task<string> Names(ShopQuery query) => NamesAsync(db, query with { Sort = ShopQuery.PriceAscending });
        static string[] List(params string[] values) => values;

        Assert.Equal("Pambıq köynək, Yay donu, Cins gödəkçə, Yun palto", await Names(new()));
        Assert.Equal("Yun palto, Cins gödəkçə, Yay donu, Pambıq köynək", await NamesAsync(db, new() { Sort = ShopQuery.PriceDescending }));
        Assert.StartsWith("Pambıq köynək", await Names(new() { Gender = Gender.Women }));
        Assert.Equal("Cins gödəkçə", await Names(new() { Gender = Gender.Men }));
        Assert.Equal("Pambıq köynək, Cins gödəkçə, Yun palto", await Names(new() { Categories = List("ust-geyim") })); // alt kateqoriya daxil
        Assert.Equal("Pambıq köynək", await Names(new() { Categories = List("koynekler") }));
        Assert.Equal("Pambıq köynək, Yay donu", await Names(new() { Categories = List("koynekler", "donlar") }));
        Assert.Equal("Yun palto", await Names(new() { OnlySale = true }));
        Assert.Equal("Yay donu", await Names(new() { OnlyNew = true }));
        Assert.Equal("Yay donu, Cins gödəkçə", await Names(new() { MinPrice = 90, MaxPrice = 80 })); // tərs yazılmış aralıq

        // M ağ və L qara var, amma M qara yoxdur: köynək uyğun gəlmir
        Assert.Equal("Cins gödəkçə", await Names(new() { Sizes = List("M"), Colors = List("qara") }));
        Assert.Equal("Pambıq köynək", await Names(new() { Colors = List("ag") })); // donun ağı bitib
    }

    [DatabaseFact]
    public async Task Search_understands_azerbaijani_words_and_ignores_unsafe_text()
    {
        await using var db = await SeedAsync();
        Assert.Equal("Pambıq köynək", await NamesAsync(db, new() { Q = "KOYNEK" }));
        Assert.Equal("Yun palto", await NamesAsync(db, new() { Q = "qara qadın palto" }));
        Assert.Equal("Yay donu", await NamesAsync(db, new() { Q = " donlar " }));
        foreach (var text in new[] { "%", "_", "\\", "'; DROP TABLE \"Products\"; --", "köynək yoxdur" }) Assert.Equal("", await NamesAsync(db, new() { Q = text }));
        await NamesAsync(db, new() { Q = "\0" + new string('a', 99) + "😀" });
        Assert.Equal(1, (await new CatalogService(db).SuggestAsync("palto", 4, default)).Total);
        Assert.Equal(0, (await new CatalogService(db).SuggestAsync("p", 4, default)).Total);
    }

    [DatabaseFact]
    public async Task Hidden_products_are_not_reachable_anywhere()
    {
        await using var db = await SeedAsync();
        var products = await db.Products.Include(p => p.Variants).ToListAsync();
        var ids = products.Select(p => p.Id).ToArray();
        var variantIds = products.SelectMany(p => p.Variants).Select(v => v.Id).ToArray();
        products.Single(p => p.Name == "Yay donu").IsActive = false;
        products.Single(p => p.Name == "Cins gödəkçə").IsDeleted = true;
        await db.SaveChangesAsync();
        Assert.Equal("Yun palto, Pambıq köynək", await NamesAsync(db, new()));

        (await db.Categories.SingleAsync(c => c.Slug == "ust-geyim")).IsActive = false; // ana kateqoriya gizlidir
        await db.SaveChangesAsync();
        var catalog = new CatalogService(db);
        Assert.Equal("", await NamesAsync(db, new()));
        foreach (var product in products) Assert.Null(await catalog.GetProductAsync(product.Slug, default));
        Assert.Empty(await catalog.GetCardsAsync(ids, default));
        Assert.Empty(await catalog.GetCartVariantsAsync(variantIds, default));
        var home = await catalog.GetHomeAsync(default);
        Assert.Empty(home.Women.Concat(home.Men).Concat(home.New).Concat(home.BestSellers));
        Assert.Empty(home.Navigation.Women.Concat(home.Navigation.Men));
    }

    [DatabaseFact]
    public async Task Cart_data_has_current_price_and_only_sellable_variants()
    {
        await using var db = await SeedAsync();
        var shirt = await db.Products.Include(p => p.Variants).SingleAsync(p => p.Name == "Pambıq köynək");
        shirt.Price = 45.5m;
        shirt.Variants.Single(v => v.StockQuantity == 2).IsActive = false;
        await db.SaveChangesAsync();
        var ids = await db.ProductVariants.Select(v => v.Id).ToArrayAsync();
        var variants = await new CatalogService(db).GetCartVariantsAsync(ids.Append(999_999).ToArray(), default);

        Assert.Equal(3, variants.Count); // passiv və stoku bitmiş variantlar yoxdur
        var line = variants.Single(v => v.Name == "Pambıq köynək");
        Assert.Equal((45.5m, 3, "Ağ", "M"), (line.Price, line.Stock, line.Color, line.Size));
    }

    [DatabaseFact]
    public async Task Best_sellers_come_from_orders_and_ignore_cancelled_ones()
    {
        await using var db = await SeedAsync();
        for (var i = 0; i < 6; i++) // ana səhifənin yuxarı bölmələrini dolduran yeni məhsullar
            db.Products.Add(Product(await db.Categories.FirstAsync(c => c.Slug == "donlar"), $"Yeni don {i}", 60, i < 3 ? Gender.Women : Gender.Men));
        await db.SaveChangesAsync();
        var variants = await db.ProductVariants.Include(v => v.Product).ToListAsync();
        int Variant(string product) => variants.First(v => v.Product.Name == product).Id;
        Assert.False((await new CatalogService(db).GetHomeAsync(default)).HasSales);

        await TestData.AddOrderAsync(db, Variant("Pambıq köynək"));
        for (var i = 0; i < 2; i++) (await TestData.AddOrderAsync(db, Variant("Yun palto"))).Status = OrderStatus.Cancelled;
        await db.SaveChangesAsync();
        var home = await new CatalogService(db).GetHomeAsync(default);
        Assert.True(home.HasSales);
        Assert.Equal("Pambıq köynək", home.BestSellers[0].Name);
        Assert.Empty(home.BestSellers.Select(p => p.Id).Intersect(home.Women.Concat(home.Men).Select(p => p.Id)));
    }

    [DatabaseFact]
    public async Task Product_page_shows_stock_and_encodes_admin_text()
    {
        await using var db = await SeedAsync();
        var shirt = await db.Products.SingleAsync(p => p.Name == "Pambıq köynək");
        shirt.Description = "<script>alert(1)</script>";
        await db.SaveChangesAsync();
        using var app = TestApp.Create(_database);
        var client = TestApp.CreateClient(app);

        var html = await client.GetStringAsync("/mehsul/pambiq-koynek");
        Assert.DoesNotContain("<script>alert", html);
        var variants = JsonDocument.Parse(WebUtility.HtmlDecode(Regex.Match(html, "data-variants=\"([^\"]*)\"").Groups[1].Value)).RootElement;
        Assert.Equal(new[] { 3, 2 }, variants.EnumerateArray().Select(v => v.GetProperty("stock").GetInt32()));
        Assert.Matches("value=\"L\" disabled", html); // seçilmiş ağ rəngdə L yoxdur
        Assert.Contains("Stokda yoxdur", await client.GetStringAsync("/mehsul/yay-donu"));
    }
}

/// <summary>40 demo məhsul üzərində səhifələmə və səhv parametrlər.</summary>
public class ShopPageTests : IClassFixture<DemoDatabaseFixture>
{
    private readonly DemoDatabaseFixture _database;

    public ShopPageTests(DemoDatabaseFixture database) => _database = database;

    [DatabaseFact]
    public async Task Paging_covers_every_product_once()
    {
        await using var db = _database.CreateContext();
        var catalog = new CatalogService(db);
        var seen = new List<int>();
        foreach (var page in new[] { 1, 2, 3, 4 }) seen.AddRange((await catalog.SearchAsync(new() { Page = page }, default)).Products.Items.Select(p => p.Id));
        Assert.Equal(40, seen.Count);
        Assert.Equal(40, seen.Distinct().Count());

        Assert.Equal(4, (await catalog.SearchAsync(new() { Page = int.MaxValue }, default)).Products.Page);
        Assert.Equal(1, (await catalog.SearchAsync(new() { Page = -5 }, default)).Products.Page);
    }

    [DatabaseTheory]
    [InlineData("?gender=robot&category=yoxdur&size=ZZ&color=yoxdur&sort=x&page=abc&minPrice=ucuz&new=bəli", "40 məhsul")]
    [InlineData("?category=&size=&color=&sort=&q=&page=&minPrice=&maxPrice=", "40 məhsul")]
    [InlineData("?gender=5", "40 məhsul")]
    [InlineData("?maxPrice=99999999999999999999999&minPrice=-1", "40 məhsul")]
    [InlineData("?q=%00%F0%9F%98%80", "40 məhsul")]
    [InlineData("?q=%3Cscript%3Ealert(1)%3C/script%3E", "0 məhsul")]
    public async Task Invalid_parameters_are_ignored(string query, string count)
    {
        using var app = TestApp.Create(_database);
        var response = await TestApp.CreateClient(app).GetAsync("/magaza" + query);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($">{count}<", html);
        Assert.DoesNotContain("<script>alert", html);
    }

    [DatabaseFact]
    public async Task Links_keep_the_other_filters()
    {
        using var app = TestApp.Create(_database);
        var html = WebUtility.HtmlDecode(await TestApp.CreateClient(app).GetStringAsync("/magaza?gender=women&sale=true&size=M&size=S&sort=price-asc"));
        Assert.Contains("href=\"/magaza?gender=women&size=S&sale=true&sort=price-asc\" aria-label=\"Ölçü M: filteri sil\"", html);
        Assert.Contains("href=\"/magaza?gender=women&sort=price-asc\"", html); // sıfırlama
        Assert.Contains("href=\"/magaza?size=S&size=M&sale=true&sort=price-asc\"", html); // "Hamısı" bölməsi
    }
}
