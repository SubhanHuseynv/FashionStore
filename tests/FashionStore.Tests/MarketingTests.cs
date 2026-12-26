using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data.Seed;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using FashionStore.Services.Images;
using FashionStore.Validators;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Hər testin öz mağazası var: ayarlar və kampaniyalar bütün saytı dəyişir.</summary>
public class MarketingTests : IAsyncLifetime
{
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
    private const string AdminPassword = "uzun-admin-parolu";

    private readonly BaseDatabaseFixture _database = new();

    public Task InitializeAsync() => _database.InitializeAsync();
    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task<(WebApplicationFactory<Program> App, HttpClient Admin)> StartAsync()
    {
        var app = Create(_database, null, ("Admin:Email", "admin@mail.az"), ("Admin:Password", AdminPassword));
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        var admin = CreateClient(app);
        await LoginAsync(admin, "admin@mail.az", AdminPassword, "/admin");
        return (app, admin);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string url, Dictionary<string, string> fields, string? fileField = null, IEnumerable<int>? products = null, string? page = null)
    {
        var html = await client.GetStringAsync(page ?? url);
        var form = new MultipartFormDataContent { { new StringContent(FormToken(html)), "__RequestVerificationToken" } };
        foreach (var (key, value) in fields) form.Add(new StringContent(value), key);
        foreach (var id in products ?? Array.Empty<int>()) form.Add(new StringContent(id.ToString()), "ProductIds");
        if (fileField != null) form.Add(new ByteArrayContent(Png), fileField, "a.png");
        return await client.PostAsync(url, form);
    }

    private static async Task<string> TextAsync(HttpClient client, string url) => WebUtility.HtmlDecode(await client.GetStringAsync(url)).Replace('\u00a0', ' ');

    private static Dictionary<string, string> With(Dictionary<string, string> fields, params (string Key, string Value)[] changes)
    {
        var copy = new Dictionary<string, string>(fields);
        foreach (var (key, value) in changes) copy[key] = value;
        return copy;
    }

    // ----- Kampaniyalar -----

    private static Campaign NewCampaign(DiscountType type, decimal value, int startsInHours, int endsInHours, bool isActive, params Product[] products)
    {
        var campaign = new Campaign { Name = "K", DiscountType = type, DiscountValue = value, StartsAt = DateTime.UtcNow.AddHours(startsInHours), EndsAt = DateTime.UtcNow.AddHours(endsInHours), IsActive = isActive };
        campaign.Products.AddRange(products.Select(p => new CampaignProduct { ProductId = p.Id }));
        return campaign;
    }

    [DatabaseFact]
    public async Task Lowest_price_wins_and_discounts_do_not_stack()
    {
        await using var db = _database.CreateContext();
        var products = new List<Product>();
        foreach (var price in new decimal[] { 100, 60, 60, 33.33m, 10, 50 }) products.Add((await TestData.AddProductAsync(db, price, 5)).Product);
        (products[1].OldPrice, products[2].OldPrice) = (100, 100); // öz endirimi 40%
        await db.SaveChangesAsync();
        db.Campaigns.AddRange(
            NewCampaign(DiscountType.Percentage, 20, -1, 1, true, products[0], products[1], products[3]),
            NewCampaign(DiscountType.FixedAmount, 50, -1, 1, true, products[0], products[2], products[4]), // 10 AZN-lik məhsul mənfiyə düşmür
            NewCampaign(DiscountType.Percentage, 90, 1, 2, true, products[5]), NewCampaign(DiscountType.Percentage, 90, -2, -1, true, products[5]),
            NewCampaign(DiscountType.Percentage, 90, -1, 1, false, products[5]));
        await db.SaveChangesAsync();

        var catalog = new CatalogService(db);
        var cards = await catalog.GetCardsAsync(products.Select(p => p.Id).ToArray(), default);
        Assert.Equal(new (decimal, decimal?)[] { (50, 100), (60, 100), (50, 100), (26.66m, 33.33m), (10, null), (50, null) }, cards.Select(c => (c.Price, c.OldPrice)).ToArray());
        foreach (var card in cards)
        {
            var page = (await catalog.GetProductAsync(card.Slug, default))!.Product;
            Assert.Equal((card.Price, card.OldPrice), (page.Price, page.OldPrice));
        }

        async Task<string> FindAsync(ShopQuery query) => string.Join(",", (await catalog.SearchAsync(query, default)).Products.Items.Select(c => products.FindIndex(p => p.Id == c.Id)));
        Assert.Equal("3,2,1,0", await FindAsync(new ShopQuery { OnlySale = true }));
        Assert.Equal("4,3,5,2,0,1", await FindAsync(new ShopQuery { Sort = ShopQuery.PriceAscending }));
        Assert.Equal("5,2,0", await FindAsync(new ShopQuery { MinPrice = 40, MaxPrice = 55 }));
        Assert.True((await catalog.GetHomeAsync(default)).HasDiscounts);
    }

    [DatabaseFact]
    public async Task Admin_campaign_reaches_the_cart_and_the_order()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        await using var db = _database.CreateContext();
        var (product, variants) = await TestData.AddProductAsync(db, 40, 9);
        var client = CreateClient(app);
        await FetchPostAsync(client, "/sebet/elave", ("variantId", variants[0]), ("quantity", 2));
        var seen = await client.GetStringAsync("/sifaris");
        Assert.Contains("85,00 AZN", await TextAsync(client, "/sifaris"));

        var today = StoreClock.ToLocal(DateTime.UtcNow);
        var form = new Dictionary<string, string>
        {
            ["Name"] = "Yay endirimi", ["DiscountType"] = "Percentage", ["DiscountValue"] = "25", ["IsActive"] = "true",
            ["StartsAt"] = today.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm"), ["EndsAt"] = today.AddDays(1).ToString("yyyy-MM-ddTHH:mm")
        };
        const string url = "/admin/kampaniyalar/yeni";
        var ids = new[] { product.Id };
        foreach (var bad in new[]
        {
            With(form, ("DiscountValue", "95")), With(form, ("DiscountValue", "0")), With(form, ("DiscountValue", "-5")), With(form, ("DiscountType", "7")), With(form, ("Name", "")),
            With(form, ("DiscountType", "FixedAmount"), ("DiscountValue", "40")), With(form, ("EndsAt", form["StartsAt"])), With(form, ("StartsAt", "0001-01-01T00:00")), With(form, ("EndsAt", ""))
        }) Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, bad, products: ids)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, form)).StatusCode); // məhsulsuz
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, form, products: new[] { 999_999 })).StatusCode);
        Assert.Empty(await db.Campaigns.ToListAsync());

        Assert.Equal("/admin/kampaniyalar", (await SendAsync(admin, url, form, products: ids.Concat(ids))).Headers.Location?.ToString());
        var campaign = await db.Campaigns.AsNoTracking().Include(c => c.Products).SingleAsync();
        Assert.Single(campaign.Products);
        Assert.InRange(campaign.StartsAt, DateTime.UtcNow.AddMinutes(-7), DateTime.UtcNow.AddMinutes(-4)); // Bakı vaxtı UTC-yə çevrilib
        var edit = await admin.GetStringAsync("/admin/kampaniyalar/" + campaign.Id);
        Assert.Contains($"value=\"{form["StartsAt"]}\"", edit);
        Assert.Matches($"value=\"{product.Id}\" checked", edit);

        // Form köhnə qiymətlə açılmışdı: alıcı yeni məbləği görmədən sifariş yaranmır
        async Task<HttpResponseMessage> OrderAsync(string html)
        {
            var fields = Regex.Matches(Regex.Match(html, "<form[^>]*id=\"checkoutForm\".*?</form>", RegexOptions.Singleline).Value, "<input[^>]*type=\"hidden\"[^>]*>").Select(m => m.Value)
                .ToDictionary(i => Regex.Match(i, "name=\"([^\"]*)\"").Groups[1].Value, i => Regex.Match(i, "value=\"([^\"]*)\"").Groups[1].Value);
            foreach (var (key, value) in new[] { ("FirstName", "Leyla"), ("LastName", "Əliyeva"), ("PhoneNumber", "0501234567"), ("City", "Bakı"), ("Address", "Nizami küçəsi 10") }) fields[key] = value;
            return await client.PostAsync("/sifaris", new FormUrlEncodedContent(fields));
        }
        Assert.Equal(HttpStatusCode.OK, (await OrderAsync(seen)).StatusCode);
        Assert.Equal(0, await db.Orders.CountAsync());
        Assert.Contains("65,00 AZN", await TextAsync(client, "/sifaris"));
        Assert.Equal(HttpStatusCode.Redirect, (await OrderAsync(await client.GetStringAsync("/sifaris"))).StatusCode);
        var order = await db.Orders.Include(o => o.Items).SingleAsync();
        Assert.Equal((30m, 60m, 65m), (order.Items[0].UnitPrice, order.Subtotal, order.TotalAmount));

        // Dayandırma və silmə qiyməti qaytarır, sifariş dəyişmir
        await SendAsync(admin, "/admin/kampaniyalar/" + campaign.Id, With(form, ("IsActive", "false")), products: ids);
        Assert.Contains("40,00 AZN", await TextAsync(client, "/mehsul/" + product.Slug));
        Assert.DoesNotContain("30,00 AZN", await TextAsync(client, "/mehsul/" + product.Slug));
        await SendAsync(admin, $"/admin/kampaniyalar/{campaign.Id}/sil", new(), page: "/admin/kampaniyalar");
        Assert.Empty(await db.Campaigns.AsNoTracking().ToListAsync());
        Assert.Equal(65m, (await db.Orders.AsNoTracking().SingleAsync()).TotalAmount);
    }

    [DatabaseFact]
    public async Task Campaign_accepts_more_products_than_the_default_form_limit()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        await using var db = _database.CreateContext();
        var category = new Category { Name = "C", Slug = "c" };
        db.Products.AddRange(Enumerable.Range(0, 1500).Select(i => new Product { Name = "P" + i, Slug = "p" + i, Description = "d", Price = 10, Category = category, CreatedAt = DateTime.UtcNow }));
        await db.SaveChangesAsync();
        var form = new Dictionary<string, string> { ["Name"] = "Hamısı", ["DiscountType"] = "Percentage", ["DiscountValue"] = "10", ["IsActive"] = "true", ["StartsAt"] = "2026-01-01T00:00", ["EndsAt"] = "2099-01-01T00:00" };
        Assert.Equal(HttpStatusCode.Redirect, (await SendAsync(admin, "/admin/kampaniyalar/yeni", form, products: await db.Products.Select(p => p.Id).ToListAsync())).StatusCode);
        Assert.Equal(1500, await db.CampaignProducts.CountAsync());
    }

    // ----- Bannerlər -----

    [DatabaseFact]
    public async Task Banner_replaces_the_default_only_while_it_is_scheduled()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        var guest = CreateClient(app);
        var home = await TextAsync(guest, "/");
        Assert.Contains("Az geyim,", home);
        Assert.DoesNotContain("promoTitle", home); // endirimli məhsul yoxdur

        const string url = "/admin/bannerler/yeni";
        var form = new Dictionary<string, string> { ["Placement"] = "HomeHero", ["Title"] = "Yeni <b>mövsüm</b>", ["Subtitle"] = "Mətn", ["LinkUrl"] = "/magaza?new=true", ["LinkText"] = "Bax", ["IsActive"] = "true" };
        Assert.Contains("Şəkil seçin", await (await SendAsync(admin, url, form)).Content.ReadAsStringAsync());
        foreach (var link in new[] { "javascript:alert(1)", "//evil.example", "/\\evil.example", "http://example.com", "data:text/html,x", "https://user@evil.example" })
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, With(form, ("LinkUrl", link)), "Image")).StatusCode);
        var files = ((FakeImageStorage)app.Services.GetRequiredService<IImageStorage>()).Files;
        Assert.Empty(files);

        Assert.Equal("/admin/bannerler", (await SendAsync(admin, url, form, "Image")).Headers.Location?.ToString());
        var html = await guest.GetStringAsync("/");
        Assert.DoesNotContain("<b>mövsüm", html);
        foreach (var text in new[] { "Yeni <b>mövsüm</b>", "href=\"/magaza?new=true\">Bax</a>", "banners/" }) Assert.Contains(text, WebUtility.HtmlDecode(html));

        await using var db = _database.CreateContext();
        var banner = await db.Banners.SingleAsync();
        var edit = "/admin/bannerler/" + banner.Id;
        await SendAsync(admin, edit, With(form, ("EndsAt", "2020-01-01T00:00")));
        Assert.Contains("Az geyim,", await TextAsync(guest, "/"));
        await SendAsync(admin, edit, With(form, ("StartsAt", "2099-01-01T00:00")));
        Assert.Contains("Az geyim,", await TextAsync(guest, "/"));
        await SendAsync(admin, edit, form, "Image");
        Assert.Single(files); // köhnə fayl silinib
        await SendAsync(admin, edit + "/sil", new(), page: "/admin/bannerler");
        Assert.Empty(files);
        Assert.Contains("Az geyim,", await TextAsync(guest, "/"));
    }

    [DatabaseFact]
    public async Task Sale_section_needs_discounts_or_a_banner()
    {
        await using var db = _database.CreateContext();
        using var app = Create(_database);
        var client = CreateClient(app);
        var (product, _) = await TestData.AddProductAsync(db, 50, 1);
        Assert.DoesNotContain("promoTitle", await client.GetStringAsync("/"));
        product.OldPrice = 80;
        await db.SaveChangesAsync();
        Assert.Contains("Mövsüm sonu endirimi", await TextAsync(client, "/"));
        db.Banners.Add(new Banner { Placement = BannerPlacement.HomePromo, Title = "T", ImageUrl = "/a.jpg", IsActive = false });
        await db.SaveChangesAsync();
        Assert.DoesNotContain("promoTitle", await client.GetStringAsync("/"));
    }

    // ----- Ayarlar və çatdırılma -----

    private static readonly Dictionary<string, string> Settings = new()
    {
        ["StoreName"] = "Zərif", ["ContactEmail"] = "salam@zerif.az", ["PhoneNumber"] = "+994 12 555 44 33", ["Address"] = "Bakı, Xaqani 5", ["WorkingHours"] = "Hər gün 9–18",
        ["InstagramUrl"] = "https://www.instagram.com/zerif", ["FreeDeliveryThreshold"] = "30", ["Currency"] = "USD", ["ReturnPeriodDays"] = "21", ["LowStockThreshold"] = "2",
        ["PrimaryColor"] = "#102030", ["SecondaryColor"] = "#f0f0f0", ["SaleColor"] = "#990000", ["MetaTitle"] = "Zərif mağaza", ["MetaDescription"] = "Təsvir"
    };

    [DatabaseFact]
    public async Task Settings_change_the_whole_site_at_once()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        const string url = "/admin/ayarlar";
        foreach (var bad in new[]
        {
            ("StoreName", ""), ("ContactEmail", "abc"), ("PhoneNumber", "<script>"), ("InstagramUrl", "javascript:alert(1)"), ("FreeDeliveryThreshold", "-1"), ("Currency", "XXX"),
            ("ReturnPeriodDays", ""), ("PrimaryColor", "red;}</style>"), ("PrimaryColor", "#eeeeee"), ("SecondaryColor", "#203040"), ("SaleColor", "#ffff00")
        }) Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, With(Settings, bad))).StatusCode);
        await using var db = _database.CreateContext();
        Assert.Equal("NARIN", (await db.StoreSettings.AsNoTracking().SingleAsync()).StoreName);

        Assert.Equal(url, (await SendAsync(admin, url, Settings, "Logo")).Headers.Location?.ToString());
        var guest = CreateClient(app);
        var home = await TextAsync(guest, "/");
        foreach (var text in new[] { "<title>Zərif mağaza</title>", "--ink: #102030", "store/", "https://www.instagram.com/zerif", "Qiymətlər USD ilə" }) Assert.Contains(text, home);
        Assert.DoesNotContain("NARIN", home);
        var contact = await TextAsync(guest, "/elaqe");
        foreach (var text in new[] { "href=\"tel:+994125554433\"", "salam@zerif.az", "Xaqani 5", "21 gün", "Kuryer, Bakı (1–2 iş günü): 5,00 USD.", "Səbət 30,00 USD" }) Assert.Contains(text, contact);
        var log = await db.AuditLogs.SingleAsync(a => a.Action == "SettingsUpdated");
        Assert.Contains("FreeDeliveryThreshold", log.Details);

        // Sifarişdən sonra valyuta dəyişmir, qalan ayarlar dəyişir
        var (__, variants) = await TestData.AddProductAsync(db, 20, 3);
        await TestData.AddOrderAsync(db, variants[0]);
        await SendAsync(admin, url, With(Settings, ("Currency", "EUR"), ("StoreName", "Zərif 2"), ("RemoveLogo", "true")));
        var saved = await db.StoreSettings.AsNoTracking().SingleAsync();
        Assert.Equal(("USD", "Zərif 2", (string?)null), (saved.Currency, saved.StoreName, saved.LogoUrl));
        Assert.Empty(((FakeImageStorage)app.Services.GetRequiredService<IImageStorage>()).Files);
    }

    [DatabaseFact]
    public async Task Delivery_terms_are_managed_and_one_method_always_remains()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        await using var db = _database.CreateContext();
        var baku = await db.DeliveryMethods.AsNoTracking().SingleAsync(m => m.Name == "Kuryer, Bakı");
        var regions = await db.DeliveryMethods.AsNoTracking().SingleAsync(m => m.Id != baku.Id);
        var form = new Dictionary<string, string> { ["Name"] = "Kuryer", ["Description"] = "Sabah", ["Price"] = "6.50", ["DisplayOrder"] = "0", ["IsActive"] = "true", ["Cities"] = "Bakı\r\n  Xırdalan \r\nbakı\r\nAbşeron\r\n" };
        var url = "/admin/catdirilma/" + baku.Id;
        foreach (var bad in new[] { ("Price", ""), ("Price", "-1"), ("Price", "1.234"), ("Cities", " \n "), ("Cities", new string('a', 61)), ("Cities", "gəncə"), ("Name", "Poçt, regionlar") })
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, With(form, bad))).StatusCode);

        Assert.Equal("/admin/catdirilma", (await SendAsync(admin, url, form)).Headers.Location?.ToString());
        Assert.Equal("Bakı,Xırdalan,Abşeron", string.Join(",", await db.DeliveryCities.Where(c => c.DeliveryMethodId == baku.Id).OrderBy(c => c.DisplayOrder).Select(c => c.Name).ToListAsync()));
        Assert.Contains("Kuryer (Sabah): 6,50 AZN.", await TextAsync(CreateClient(app), "/elaqe"));

        await SendAsync(admin, $"/admin/catdirilma/{regions.Id}/sil", new(), page: "/admin/catdirilma");
        await SendAsync(admin, $"/admin/catdirilma/{baku.Id}/sil", new(), page: "/admin/catdirilma");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, With(form, ("IsActive", "false")))).StatusCode);
        Assert.True((await db.DeliveryMethods.AsNoTracking().SingleAsync()).IsActive);
        Assert.Equal(new[] { "DeliveryDeleted", "DeliveryUpdated" }, await db.AuditLogs.Select(a => a.Action).OrderBy(a => a).ToArrayAsync());
    }

    // ----- Haqqımızda -----

    [DatabaseFact]
    public async Task About_page_keeps_the_design_until_the_admin_edits_it()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        const string url = "/admin/haqqimizda";
        var guest = CreateClient(app);
        var original = await TextAsync(guest, "/haqqimizda");
        foreach (var text in new[] { "NARIN Bakıda qurulub.", "<h2>Parça</h2>", "<h2>Biçim</h2>", "<h2>Xidmət</h2>", "14 gün ərzində", "photo-1763152750611-fea3ec4b914c", "photo-1606707951429-5dbb61ab34c2", "photo-1504563126294-c4df6546b61e" }) Assert.Contains(text, original);

        var form = new Dictionary<string, string>
        {
            ["Lead"] = "Bizim <b>hekayə</b>", ["Title1"] = "", ["Text1"] = "", ["Title2"] = "Ustalar", ["Text2"] = "Birinci sətir\r\nikinci", ["Title3"] = "", ["Text3"] = "", ["MainImage.Alt"] = "Emalatxana"
        };
        foreach (var bad in new[] { ("Lead", " "), ("Lead", new string('a', 601)), ("Title2", new string('a', 81)), ("LeftImage.Alt", new string('a', 301)) })
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(admin, url, With(form, bad))).StatusCode);
        Assert.Contains("NARIN Bakıda qurulub.", await TextAsync(guest, "/haqqimizda"));

        Assert.Equal(url, (await SendAsync(admin, url, form, "MainImage.File")).Headers.Location?.ToString());
        var files = ((FakeImageStorage)app.Services.GetRequiredService<IImageStorage>()).Files;
        var first = Assert.Single(files).Key;
        var html = await guest.GetStringAsync("/haqqimizda");
        foreach (var text in new[] { "&lt;b&gt;hekay", first.Split('/')[1], "alt=\"Emalatxana\"", "photo-1606707951429-5dbb61ab34c2", "Ustalar", "sətir\nikinci" }) Assert.Contains(text, html + WebUtility.HtmlDecode(html));
        foreach (var text in new[] { "<b>hekay", "<h2>Parça", "photo-1763152750611-fea3ec4b914c" }) Assert.DoesNotContain(text, html);

        await SendAsync(admin, url, form, "MainImage.File"); // yeni şəkil köhnəni əvəz edir
        Assert.NotEqual(first, Assert.Single(files).Key);
        await SendAsync(admin, url, With(form, ("MainImage.Restore", "true")));
        Assert.Empty(files);
        Assert.Contains("photo-1763152750611-fea3ec4b914c", await guest.GetStringAsync("/haqqimizda"));
        await using var db = _database.CreateContext();
        Assert.Equal(3, await db.AuditLogs.CountAsync(a => a.Action == "AboutPageUpdated"));
    }

    // ----- Müştərilər -----

    [DatabaseFact]
    public async Task Admin_edits_and_deactivates_customers_but_not_admins()
    {
        var (app, admin) = await StartAsync();
        using var _ = app;
        var (client, email) = (CreateClient(app), NewEmail());
        await RegisterAsync(client, email);
        await using var db = _database.CreateContext();
        var id = (await db.Users.AsNoTracking().SingleAsync(u => u.Email == email)).Id;
        var adminId = (await db.Users.AsNoTracking().SingleAsync(u => u.Email == "admin@mail.az")).Id;
        var (__, variants) = await TestData.AddProductAsync(db, 20, 9);
        var order = await TestData.AddOrderAsync(db, variants[0]);
        (order.UserId, order.Status, order.PaymentStatus) = (id, OrderStatus.Delivered, PaymentStatus.Paid);
        await db.SaveChangesAsync();
        Task<ApplicationUser> UserAsync(Guid key) => db.Users.AsNoTracking().SingleAsync(u => u.Id == key);

        var list = await TextAsync(admin, "/admin/musteriler");
        Assert.Contains(email, list);
        Assert.Contains("25,00 AZN", list);
        Assert.DoesNotContain($"/admin/musteriler/{adminId}", list);
        foreach (var (query, found) in new[] { ("aysel", true), ("050 123 45 67", true), (email[..12], true), ("%", false), ("yoxdur", false) })
            Assert.Equal(found, (await admin.GetStringAsync("/admin/musteriler?q=" + Uri.EscapeDataString(query))).Contains(email));
        Assert.DoesNotContain(email, await admin.GetStringAsync("/admin/musteriler?status=deaktiv"));

        var url = "/admin/musteriler/" + id;
        Assert.Contains(order.OrderNumber, await admin.GetStringAsync(url));
        Dictionary<string, string> Profile(string phone) => new()
        {
            ["Profile.Form.FirstName"] = "Nigar", ["Profile.Form.LastName"] = "Həsənova", ["Profile.Form.PhoneNumber"] = phone, ["Profile.Form.City"] = "Gəncə", ["Profile.Form.Address"] = "Atatürk pr. 15",
            ["Profile.Form.Email"] = "basqa@mail.az", ["Email"] = "basqa@mail.az"
        };
        var invalid = await SendAsync(admin, url, Profile("1"));
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        Assert.Contains("value=\"Nigar\"", await invalid.Content.ReadAsStringAsync());
        Assert.Equal(url, (await SendAsync(admin, url, Profile("0551112233"))).Headers.Location?.ToString());
        var user = await UserAsync(id);
        Assert.Equal(("Nigar Həsənova", "+994551112233", "Gəncə", email), (user.FullName, user.PhoneNumber, user.City, user.Email));

        // Deaktiv: səbəb məcburidir, giriş bağlanır, sessiya açarı dəyişir
        await SendAsync(admin, url + "/status", new() { ["IsActive"] = "false" }, page: url);
        Assert.True((await UserAsync(id)).IsActive);
        await SendAsync(admin, url + "/status", new() { ["IsActive"] = "false", ["Reason"] = "Saxta sifarişlər" }, page: url);
        var blocked = await UserAsync(id);
        Assert.False(blocked.IsActive);
        Assert.NotEqual(user.SecurityStamp, blocked.SecurityStamp);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
        Assert.Contains("Saxta sifarişlər", await TextAsync(admin, url));
        await SendAsync(admin, url + "/status", new() { ["IsActive"] = "true" }, page: url);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
        var log = await db.AuditLogs.Where(a => a.EntityId == id.ToString()).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { "CustomerUpdated", "CustomerDeactivated", "CustomerActivated" }, log.Select(a => a.Action));
        Assert.All(log, a => Assert.Equal((adminId, (string?)null), (a.UserId!.Value, a.Details)));

        // Admin hesabı bu ekrandan dəyişmir
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/musteriler/" + adminId)).StatusCode);
        await SendAsync(admin, $"/admin/musteriler/{adminId}/status", new() { ["IsActive"] = "false", ["Reason"] = "x" }, page: url);
        await SendAsync(admin, "/admin/musteriler/" + adminId, Profile("0551112233"), page: url);
        var untouched = await UserAsync(adminId);
        Assert.True(untouched.IsActive);
        Assert.NotEqual("Nigar Həsənova", untouched.FullName);
    }

    [DatabaseFact]
    public async Task Customers_and_guests_cannot_open_the_new_sections()
    {
        using var app = Create(_database);
        var customer = CreateClient(app);
        await RegisterAsync(customer, NewEmail());
        foreach (var path in new[] { "ayarlar", "catdirilma", "kampaniyalar", "kampaniyalar/yeni", "bannerler", "musteriler", "haqqimizda" })
        {
            Assert.Contains("/hesab/giris", (await CreateClient(app).GetAsync("/admin/" + path)).Headers.Location!.ToString());
            Assert.Contains("/xeta/403", (await customer.GetAsync("/admin/" + path)).Headers.Location!.ToString());
        }
        await FetchPostAsync(customer, "/admin/ayarlar", ("StoreName", "Oğurlanmış"));
        await using var db = _database.CreateContext();
        Assert.Equal("NARIN", (await db.StoreSettings.SingleAsync()).StoreName);
    }
}

public class MarketingRuleTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("/magaza?sale=true", true)]
    [InlineData("https://example.com/a", true)]
    [InlineData("//example.com", false)]
    [InlineData("/a b", false)]
    [InlineData("JavaScript:alert(1)", false)]
    [InlineData("magaza", false)]
    public void Only_local_and_https_links_are_safe(string? link, bool expected) => Assert.Equal(expected, SettingsRules.IsSafeLink(link));

    [Fact]
    public void Contrast_follows_wcag()
    {
        Assert.Equal(21, ColorContrast.Ratio("#000000", "#FFFFFF"), 1);
        Assert.Equal(1, ColorContrast.Ratio("#8c2f1f", "#8c2f1f"), 3);
        Assert.InRange(ColorContrast.Ratio("#767676", "#ffffff"), 4.5, 4.6);
    }

    [Fact]
    public void Schedule_state_is_clear()
    {
        var now = new DateTime(2026, 1, 10);
        Assert.Equal(ScheduleState.Active, Schedule.State(true, null, null, now));
        Assert.Equal(ScheduleState.Planned, Schedule.State(true, now.AddDays(1), null, now));
        Assert.Equal(ScheduleState.Ended, Schedule.State(false, null, now, now));
        Assert.Equal(ScheduleState.Stopped, Schedule.State(false, null, now.AddDays(1), now));
    }
}
