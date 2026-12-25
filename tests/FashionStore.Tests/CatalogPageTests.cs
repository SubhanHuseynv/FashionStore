using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Adminin brauzerdə etdiyi yol: formalar, CSRF, icazə.</summary>
public class CatalogPageTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public CatalogPageTests(DatabaseFixture database) => _database = database;

    private WebApplicationFactory<Program> CreateApp() => Create(_database, null, ("Admin:Email", "admin@mail.az"), ("Admin:Password", "uzun-admin-parolu"));

    private static async Task<HttpClient> LoginAdminAsync(WebApplicationFactory<Program> app)
    {
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        var client = CreateClient(app);
        await LoginAsync(client, "admin@mail.az", "uzun-admin-parolu", "/admin");
        return client;
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string page, byte[] content)
    {
        var token = Regex.Match(await client.GetStringAsync(page), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync(page + "/sekiller", new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" }, { new ByteArrayContent(content), "files", "a.jpg" }
        });
    }

    [DatabaseFact]
    public async Task Admin_creates_and_publishes_a_product()
    {
        using var app = CreateApp();
        var admin = await LoginAdminAsync(app);
        await PostAsync(admin, "/admin/kateqoriyalar/yeni", new { Name = "Köynəklər", IsActive = "true" });
        await PostAsync(admin, "/admin/reng-ve-olculer/rengler/0", new { Name = "Tünd göy", HexCode = "#112244" }, "/admin/reng-ve-olculer");
        await PostAsync(admin, "/admin/reng-ve-olculer/olculer/0", new { Name = "M" }, "/admin/reng-ve-olculer");
        await using var db = _database.CreateContext();
        var category = await db.Categories.SingleAsync();
        var color = await db.Colors.SingleAsync();
        var size = await db.Sizes.SingleAsync();

        var invalid = await PostAsync(admin, "/admin/mehsullar/yeni", new { Name = "", Description = "d", Price = "abc", CategoryId = category.Id, Gender = "Men" });
        var html = await invalid.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        Assert.Contains("Bu sahəni doldurun.", html);
        Assert.DoesNotContain("is not valid", html);

        var created = await PostAsync(admin, "/admin/mehsullar/yeni", new { Name = "Kətan <b>köynək</b>", Description = "Yüngül", Price = "49.90", OldPrice = "60", CategoryId = category.Id, Gender = "Men", IsActive = "true" });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var page = created.Headers.Location!.ToString();
        var product = await db.Products.AsNoTracking().SingleAsync();
        Assert.Equal((49.90m, 60m, false), (product.Price, product.OldPrice, product.IsActive)); // yeni məhsul gizlidir
        html = await admin.GetStringAsync(page);
        Assert.DoesNotContain("<b>köynək</b>", html);

        async Task<HttpResponseMessage> PublishAsync()
        {
            var version = Regex.Match(await admin.GetStringAsync(page), "name=\"Version\" value=\"(\\d+)\"").Groups[1].Value;
            return await PostAsync(admin, page, new { Name = "Kətan köynək", Slug = "ketan-koynek", Description = "Yüngül", Price = "49.90", CategoryId = category.Id, Gender = "Men", IsActive = "true", Version = version });
        }
        Assert.Contains("ən azı bir şəkil", await (await PublishAsync()).Content.ReadAsStringAsync());
        await UploadAsync(admin, page, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 });
        await UploadAsync(admin, page, System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
        Assert.Equal(1, await db.ProductImages.CountAsync());
        Assert.Contains("aktiv variant", await (await PublishAsync()).Content.ReadAsStringAsync());

        await PostAsync(admin, page + "/variantlar", new { ColorId = color.Id, SizeIds = size.Id, StockQuantity = 4 }, page);
        await PostAsync(admin, page + "/variantlar", new { ColorId = color.Id, SizeIds = size.Id, StockQuantity = 4 }, page); // təkrar əlavə olunmur
        var variant = await db.ProductVariants.AsNoTracking().SingleAsync();
        Assert.Equal((4, $"P{product.Id:0000}-TUND-GOY-M"), (variant.StockQuantity, variant.Sku));
        Assert.Equal(HttpStatusCode.Redirect, (await PublishAsync()).StatusCode);
        Assert.True((await db.Products.AsNoTracking().SingleAsync()).IsActive);

        await PostAsync(admin, $"/admin/stok/{variant.Id}", new { IsDecrease = "true", Quantity = 1 }); // səbəb yoxdur
        Assert.Equal(4, (await db.ProductVariants.AsNoTracking().SingleAsync()).StockQuantity);
        await PostAsync(admin, $"/admin/stok/{variant.Id}", new { IsDecrease = "true", Quantity = 1, Note = "Zədəli" });
        Assert.Contains("Zədəli", await admin.GetStringAsync($"/admin/stok/{variant.Id}"));
        Assert.Equal(3, (await db.ProductVariants.AsNoTracking().SingleAsync()).StockQuantity);

        foreach (var url in new[] { "/admin", "/admin/mehsullar?q=ketan&gender=Men&status=satisda&page=x", "/admin/kateqoriyalar", $"/admin/kateqoriyalar/{category.Id}", "/admin/stok?status=azalan", "/admin/reng-ve-olculer" })
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/mehsullar/99999")).StatusCode);

        // Müştəri və CSRF tokeni olmayan sorğu heç nə dəyişə bilmir
        var customer = CreateClient(app);
        await RegisterAsync(customer, NewEmail());
        foreach (var url in new[] { "/admin/mehsullar", page, "/admin/kateqoriyalar", "/admin/stok", "/admin/reng-ve-olculer" })
            Assert.Contains("/xeta/403", (await customer.GetAsync(url)).Headers.Location?.ToString());
        var denied = await PostAsync(customer, page + "/arxivle", new { }, "/hesab");
        Assert.Contains("/xeta/403", denied.Headers.Location?.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(page + "/arxivle", new FormUrlEncodedContent(new Dictionary<string, string>()))).StatusCode);
        Assert.False((await db.Products.AsNoTracking().SingleAsync()).IsDeleted);
    }
}
