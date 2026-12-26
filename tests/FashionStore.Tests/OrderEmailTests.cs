using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Data.Seed;
using FashionStore.Models.Enums;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Mağazaya yeni sifariş, müştəriyə status məktubu.</summary>
public class OrderEmailTests : IAsyncLifetime
{
    private const string AdminPassword = "uzun-admin-parolu";
    private readonly BaseDatabaseFixture _database = new();
    private readonly FakeEmailSender _emails = new();

    public Task InitializeAsync() => _database.InitializeAsync();
    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task WaitAsync(int count)
    {
        for (var i = 0; i < 100 && _emails.Sent.Count < count; i++) await Task.Delay(50);
        await Task.Delay(150); // artıq məktub da görünsün
        Assert.Equal(count, _emails.Sent.Count);
    }

    private static async Task CheckoutAsync(WebApplicationFactory<Program> app, int variant, string email)
    {
        var client = CreateClient(app);
        await FetchPostAsync(client, "/sebet/elave", ("variantId", variant), ("quantity", 1));
        var form = Regex.Match(await client.GetStringAsync("/sifaris"), "<form[^>]*id=\"checkoutForm\".*?</form>", RegexOptions.Singleline).Value;
        var fields = Regex.Matches(form, "<input[^>]*type=\"hidden\"[^>]*>").Select(m => m.Value)
            .ToDictionary(i => Regex.Match(i, "name=\"([^\"]*)\"").Groups[1].Value, i => Regex.Match(i, "value=\"([^\"]*)\"").Groups[1].Value);
        foreach (var (key, value) in new[]
        {
            ("FirstName", "Leyla"), ("LastName", "<b>Əliyeva</b>"), ("PhoneNumber", "050 123 45 67"), ("City", "Bakı"), ("Address", "Nizami küçəsi 10"), ("Email", email), ("Note", "Zəng\r\n<i>edin</i>")
        }) fields[key] = value;
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync("/sifaris", new FormUrlEncodedContent(fields))).StatusCode);
    }

    [DatabaseFact]
    public async Task Store_and_customer_are_told_about_the_order()
    {
        using var app = Create(_database, _emails, ("Admin:Email", "admin@mail.az"), ("Admin:Password", AdminPassword));
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        int variant;
        await using (var db = _database.CreateContext())
        {
            variant = (await TestData.AddProductAsync(db, 20, 5)).Variants[0];
            (await db.StoreSettings.SingleAsync()).ContactEmail = "magaza@mail.az";
            await db.SaveChangesAsync();
        }
        await app.Services.GetRequiredService<StoreContext>().ReloadAsync();

        await CheckoutAsync(app, variant, ""); // e-poçtsuz sifariş: yalnız mağazaya
        await WaitAsync(1);
        await CheckoutAsync(app, variant, "leyla@mail.az");
        await WaitAsync(3);
        await using var check = _database.CreateContext();
        var orders = await check.Orders.AsNoTracking().OrderBy(o => o.Id).ToListAsync();
        var (silent, order) = (orders[0], orders[1]);
        var store = _emails.Sent.Single(m => m.Subject == "Yeni sifariş " + order.OrderNumber);
        Assert.Equal(("magaza@mail.az", "leyla@mail.az"), (store.To, store.ReplyTo));
        foreach (var text in new[] { "https://magaza.test/admin/sifarisler/" + order.Id, "+994501234567", "&lt;i&gt;edin", "&lt;b&gt;" }) Assert.Contains(text, store.Html + WebUtility.HtmlDecode(store.Html));
        foreach (var text in new[] { "<i>", "<b>Ə", "token=" }) Assert.DoesNotContain(text, store.Html); // izləmə linki yalnız müştəridədir

        var admin = CreateClient(app);
        await LoginAsync(admin, "admin@mail.az", AdminPassword);
        async Task ChangeAsync(int id, OrderStatus target, string reason = "", string? version = null)
        {
            var url = "/admin/sifarisler/" + id;
            version ??= Regex.Match(await admin.GetStringAsync(url), "name=\"Version\"[^>]*value=\"(\\d+)\"").Groups[1].Value;
            Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(admin, url + "/status", new { Target = target, Reason = reason, Version = version, GoodsReturned = "false" }, url)).StatusCode);
        }
        await ChangeAsync(silent.Id, OrderStatus.Confirmed);
        await ChangeAsync(order.Id, OrderStatus.Confirmed);
        await ChangeAsync(order.Id, OrderStatus.Shipped, version: "1"); // köhnəlmiş səhifə: dəyişiklik yoxdur, məktub da
        await WaitAsync(4);
        await ChangeAsync(order.Id, OrderStatus.Cancelled, "Daxili qeyd");
        await WaitAsync(5);
        var mails = _emails.Sent.Skip(3).ToList();
        Assert.All(mails, m => Assert.Equal("leyla@mail.az", m.To));
        Assert.Equal(new[] { $"Sifariş {order.OrderNumber}: təsdiqləndi", $"Sifariş {order.OrderNumber}: ləğv olundu" }, mails.Select(m => m.Subject));
        Assert.All(mails, m => Assert.DoesNotContain("Daxili", m.Html));
        Assert.Contains("magaza@mail.az", mails[0].Html);
    }
}
