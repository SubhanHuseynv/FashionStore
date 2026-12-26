using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Müştəri hesabı: profil, şifrə, yalnız öz sifarişləri və rəylər.</summary>
public class CustomerTests : IClassFixture<BaseDatabaseFixture>
{
    private readonly BaseDatabaseFixture _database;

    public CustomerTests(BaseDatabaseFixture database) => _database = database;

    private async Task<(HttpClient Client, Guid Id, string Email)> CustomerAsync(WebApplicationFactory<Program> app)
    {
        var (client, email) = (CreateClient(app), NewEmail());
        await RegisterAsync(client, email);
        await using var db = _database.CreateContext();
        return (client, (await db.Users.SingleAsync(u => u.Email == email)).Id, email);
    }

    private async Task<(Product Product, int Variant)> ProductAsync()
    {
        await using var db = _database.CreateContext();
        var (product, variants) = await TestData.AddProductAsync(db, 20, 9);
        return (product, variants[0]);
    }

    private async Task<string> OrderAsync(int variant, Guid? user, OrderStatus status = OrderStatus.Delivered)
    {
        await using var db = _database.CreateContext();
        var order = await TestData.AddOrderAsync(db, variant);
        (order.UserId, order.Status) = (user, status);
        await db.SaveChangesAsync();
        return order.OrderNumber;
    }

    private static Task<HttpResponseMessage> SaveProfileAsync(HttpClient client, string first = "Nigar", string phone = "0551112233", string city = "Gəncə", string address = "Atatürk pr. 15") =>
        PostAsync(client, "/hesab", new { FirstName = first, LastName = "Həsənova", PhoneNumber = phone, City = city, Address = address, Email = "basqa@mail.az", IsActive = "false", Id = Guid.NewGuid() });

    [DatabaseFact]
    public async Task Profile_is_saved_and_fills_the_checkout()
    {
        var (_, variant) = await ProductAsync();
        using var app = Create(_database);
        var (client, id, email) = await CustomerAsync(app);
        Assert.Equal("/hesab", (await SaveProfileAsync(client)).Headers.Location?.ToString());
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/hesab"));
        foreach (var text in new[] { "yadda saxlanıldı", "Nigar Həsənova", "value=\"Atatürk pr. 15\"", "<option selected=\"selected\">Gəncə" }) Assert.Contains(text, html);

        await using var db = _database.CreateContext();
        var user = await db.Users.SingleAsync(u => u.Id == id);
        Assert.Equal(("+994551112233", email, true), (user.PhoneNumber, user.Email, user.IsActive)); // artıq sahələr nəzərə alınmır
        await FetchPostAsync(client, "/sebet/elave", ("variantId", variant), ("quantity", 1));
        Assert.Contains("value=\"Atatürk pr. 15\"", WebUtility.HtmlDecode(await client.GetStringAsync("/sifaris")));

        foreach (var response in new[] { await SaveProfileAsync(client, first: ""), await SaveProfileAsync(client, phone: "1"), await SaveProfileAsync(client, city: "Paris"), await SaveProfileAsync(client, address: "a") })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Matches("field__error\"[^>]*>[^<\\s]", await response.Content.ReadAsStringAsync());
        }
        Assert.Equal("Nigar Həsənova", (await db.Users.AsNoTracking().SingleAsync(u => u.Id == id)).FullName);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveProfileAsync(client, city: "", address: "")).StatusCode);
    }

    [DatabaseFact]
    public async Task Password_change_needs_the_current_password_and_locks()
    {
        using var app = Create(_database);
        var (client, id, email) = await CustomerAsync(app);
        Task<HttpResponseMessage> ChangeAsync(string current, string next, string? confirm = null) =>
            PostAsync(client, "/hesab/sifre", new { CurrentPassword = current, Password = next, ConfirmPassword = confirm ?? next });
        async Task<string> StampAsync()
        {
            await using var db = _database.CreateContext();
            return (await db.Users.SingleAsync(u => u.Id == id)).SecurityStamp ?? "";
        }

        var stamp = await StampAsync();
        Assert.Contains("Cari şifrə yanlışdır", await (await ChangeAsync("sehv-parol", "yeni-Parol-22")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(Password, "qisa")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(Password, "yeni-Parol-22", "basqa")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(Password, Password)).StatusCode);
        Assert.Equal(stamp, await StampAsync());

        Assert.Equal("/hesab", (await ChangeAsync(Password, "yeni-Parol-22")).Headers.Location?.ToString());
        Assert.NotEqual(stamp, await StampAsync()); // digər sessiyalar bağlanır
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hesab")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(CreateClient(app), email, "yeni-Parol-22")).StatusCode);

        for (var i = 0; i < 5; i++) await ChangeAsync("sehv-parol", "yeni-Parol-33");
        Assert.Contains("15 dəqiqə", await (await ChangeAsync("yeni-Parol-22", "yeni-Parol-33")).Content.ReadAsStringAsync());
    }

    [DatabaseFact]
    public async Task Customer_sees_only_own_orders()
    {
        var (product, variant) = await ProductAsync();
        using var app = Create(_database);
        var (owner, ownerId, _) = await CustomerAsync(app);
        var (other, _, _) = await CustomerAsync(app);
        var number = await OrderAsync(variant, ownerId);
        var guest = await OrderAsync(variant, null);

        var list = await owner.GetStringAsync("/hesab/sifarisler");
        Assert.Contains(number, list);
        Assert.DoesNotContain(guest, list);
        var html = await owner.GetStringAsync("/hesab/sifarisler/" + number);
        foreach (var text in new[] { product.Name, "Test küçəsi 1", "+994501234567", "rəy yaz" }) Assert.Contains(text, WebUtility.HtmlDecode(html));

        Assert.Contains("Hələ sifariş yoxdur", await other.GetStringAsync("/hesab/sifarisler?page=-5"));
        foreach (var foreign in new[] { number, guest, "0" })
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/hesab/sifarisler/" + foreign)).StatusCode);
        foreach (var url in new[] { "/hesab", "/hesab/sifre", "/hesab/sifarisler", "/hesab/sifarisler/" + number })
            Assert.StartsWith("/hesab/giris", (await CreateClient(app).GetAsync(url)).Headers.Location?.PathAndQuery);
    }

    [DatabaseFact]
    public async Task Order_page_hides_corrections_and_pages_work()
    {
        var (_, variant) = await ProductAsync();
        using var app = Create(_database);
        var (client, id, _) = await CustomerAsync(app);
        for (var i = 0; i < 9; i++) await OrderAsync(variant, id, OrderStatus.Pending);
        await using var db = _database.CreateContext();
        var first = await TestData.AddOrderAsync(db, variant);
        first.UserId = id;
        first.CreatedAt = DateTime.UtcNow.AddDays(-2);
        first.Status = OrderStatus.Confirmed;
        OrderStatusHistory Step(OrderStatus from, OrderStatus to, OrderStatusChangeType type) => new()
        {
            Order = first, FromStatus = from, ToStatus = to, ChangeType = type, ChangedByName = "Gizli Admin", Reason = "Daxili səbəb", CreatedAt = DateTime.UtcNow
        };
        db.OrderStatusHistory.Add(Step(OrderStatus.Pending, OrderStatus.Confirmed, OrderStatusChangeType.Transition));
        await db.SaveChangesAsync();
        db.OrderStatusHistory.Add(Step(OrderStatus.Confirmed, OrderStatus.Processing, OrderStatusChangeType.Transition));
        await db.SaveChangesAsync();
        db.OrderStatusHistory.Add(Step(OrderStatus.Processing, OrderStatus.Confirmed, OrderStatusChangeType.Correction));
        await db.SaveChangesAsync();
        await OrderAsync(variant, id, OrderStatus.Pending);

        var html = await client.GetStringAsync("/hesab/sifarisler/" + first.OrderNumber);
        foreach (var secret in new[] { "Gizli Admin", "Daxili səbəb", "Hazırlanır" }) Assert.DoesNotContain(secret, WebUtility.HtmlDecode(html));
        Assert.Equal(2, Regex.Matches(html, "<time ").Count);
        Assert.DoesNotContain(first.OrderNumber, await client.GetStringAsync("/hesab/sifarisler"));
        Assert.Contains(first.OrderNumber, await client.GetStringAsync("/hesab/sifarisler?page=2"));
    }

    [DatabaseFact]
    public async Task Only_buyers_can_review_and_text_waits_for_the_admin()
    {
        var (product, variant) = await ProductAsync();
        using var app = Create(_database, null, ("Admin:Email", "admin@mail.az"), ("Admin:Password", "uzun-admin-parolu"));
        var page = "/mehsul/" + product.Slug;
        var (buyer, buyerId, _) = await CustomerAsync(app);
        var (stranger, strangerId, _) = await CustomerAsync(app);
        await OrderAsync(variant, strangerId, OrderStatus.Shipped); // hələ təhvil verilməyib
        async Task<List<Review>> StoredAsync()
        {
            await using var db = _database.CreateContext();
            return await db.Reviews.Where(r => r.ProductId == product.Id).ToListAsync();
        }

        var guest = CreateClient(app);
        Assert.DoesNotContain("reviewForm", await guest.GetStringAsync(page));
        Assert.StartsWith("/hesab/giris", (await FetchPostAsync(guest, page + "/rey", ("Rating", 5))).Headers.Location?.PathAndQuery);
        Assert.Equal(page + "#reyler", (await guest.GetAsync(page + "/rey")).Headers.Location?.ToString());
        Assert.DoesNotContain("reviewForm", await stranger.GetStringAsync(page));
        await FetchPostAsync(stranger, page + "/rey", ("Rating", 5));
        Assert.Empty(await StoredAsync());

        await OrderAsync(variant, buyerId);
        foreach (var rating in new object[] { 0, 6, "", "abc" })
            Assert.Equal(HttpStatusCode.OK, (await PostAsync(buyer, page + "/rey", new { Rating = rating, Comment = "Mətn itmir" }, page)).StatusCode);
        Assert.Contains("Mətn itmir", WebUtility.HtmlDecode(await (await PostAsync(buyer, page + "/rey", new { Rating = "" , Comment = "Mətn itmir" }, page)).Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(buyer, page + "/rey", new { Rating = 5, Comment = "a\u0001b" }, page)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(buyer, page + "/rey", new { Rating = 5, Comment = new string('a', 2001) }, page)).StatusCode);
        Assert.Empty(await StoredAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await buyer.PostAsync(page + "/rey", new FormUrlEncodedContent(new Dictionary<string, string> { ["Rating"] = "5" }))).StatusCode);

        // Eyni anda bir neçə göndərmə bir rəydir
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostAsync(buyer, page + "/rey", new { Rating = 4, Comment = "<script>x</script> yaxşıdır" }, page)));
        Assert.Equal(ReviewStatus.Pending, Assert.Single(await StoredAsync()).Status);
        Assert.DoesNotContain("yaxşıdır", WebUtility.HtmlDecode(await guest.GetStringAsync(page)));

        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        var admin = CreateClient(app);
        await LoginAsync(admin, "admin@mail.az", "uzun-admin-parolu", "/admin");
        var id = (await StoredAsync()).Single().Id;
        async Task<string> VersionAsync(string status) => Regex.Match(await admin.GetStringAsync("/admin/reyler?status=" + status), $"/admin/reyler/{id}\\?.*?name=\"Version\" value=\"(\\d+)\"", RegexOptions.Singleline).Groups[1].Value;
        Task<HttpResponseMessage> DecideAsync(HttpClient client, bool approve, string version) =>
            FetchPostAsync(client, "/admin/reyler/" + id, ("Approve", approve), ("Version", version));

        var version = await VersionAsync("Pending");
        await DecideAsync(buyer, true, version); // müştəri öz rəyini təsdiqləyə bilmir
        Assert.Equal(ReviewStatus.Pending, (await StoredAsync()).Single().Status);
        await PostAsync(buyer, page + "/rey", new { Rating = 3, Comment = "Dəyişmiş mətn" }, page);
        await DecideAsync(admin, true, version); // admin köhnə mətni oxuyub
        Assert.Equal(ReviewStatus.Pending, (await StoredAsync()).Single().Status);
        Assert.Contains("rəyi dəyişib", await admin.GetStringAsync("/admin/reyler"));

        await DecideAsync(admin, true, await VersionAsync("Pending"));
        var html = WebUtility.HtmlDecode(await guest.GetStringAsync(page));
        foreach (var text in new[] { "Dəyişmiş mətn", "Aysel M.", "3,0 / 5" }) Assert.Contains(text, html);
        Assert.DoesNotContain("Məmmədova", html);
        await PostAsync(buyer, page + "/rey", new { Rating = 3, Comment = "Dəyişmiş mətn" }, page); // eyni mətn təsdiqi ləğv etmir
        Assert.Equal(ReviewStatus.Approved, (await StoredAsync()).Single().Status);
        await DecideAsync(admin, false, await VersionAsync("Approved"));
        Assert.DoesNotContain("Dəyişmiş mətn", WebUtility.HtmlDecode(await guest.GetStringAsync(page)));
        Assert.Contains("dərc olunmadı", await buyer.GetStringAsync(page));
        foreach (var client in new[] { guest, buyer }) Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync("/admin/reyler")).StatusCode);
    }

    [DatabaseFact]
    public async Task Average_counts_only_approved_reviews_and_text_is_encoded()
    {
        var (product, _) = await ProductAsync();
        await using var db = _database.CreateContext();
        for (var i = 0; i < 8; i++)
            db.Reviews.Add(new Review
            {
                User = new ApplicationUser { UserName = NewEmail(), FullName = "Ad Soyad", CreatedAt = DateTime.UtcNow }, ProductId = product.Id, Comment = $"<i>rəy {i}</i>",
                Rating = i < 6 ? 5 - i % 2 : 1, Status = i < 6 ? ReviewStatus.Approved : i == 6 ? ReviewStatus.Pending : ReviewStatus.Rejected, CreatedAt = DateTime.UtcNow.AddMinutes(i)
            });
        await db.SaveChangesAsync();
        var section = await new ReviewService(db).GetSectionAsync(product.Id, null, 1, null, default);
        Assert.Equal(("4,5", 6, 5, 2), (section.AverageText, section.Reviews.Total, section.Reviews.Items.Count, section.Reviews.PageCount));
        using var app = Create(_database);
        var html = await CreateClient(app).GetStringAsync($"/mehsul/{product.Slug}?reviewPage=2");
        Assert.Contains("2 / 2", html);
        Assert.DoesNotContain("<i>", html);
        Assert.False((await new ReviewService(db).ModerateAsync(999_999, new ReviewDecision { Version = long.MaxValue })).Succeeded);
    }
}
