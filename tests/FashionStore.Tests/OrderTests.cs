using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Services;
using FashionStore.Services.Orders;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Çatdırılma üsulları və ayarları olan, məhsulsuz baza.</summary>
public class BaseDatabaseFixture : DatabaseFixture
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        if (ServerConnection == null) return;
        await using var db = CreateContext();
        await new BaseDataSeeder(db).RunAsync();
    }
}

/// <summary>Sifarişin yaradılması brauzerin yolu ilə: səbət, form, sifariş linki.</summary>
public class CheckoutTests : IClassFixture<BaseDatabaseFixture>
{
    private readonly BaseDatabaseFixture _database;

    public CheckoutTests(BaseDatabaseFixture database) => _database = database;

    private async Task<int[]> AddProductAsync(decimal price, params int[] stocks)
    {
        await using var db = _database.CreateContext();
        return (await TestData.AddProductAsync(db, price, stocks)).Variants;
    }

    private static async Task<HttpClient> ShopperAsync(WebApplicationFactory<Program> app, params (int Variant, int Quantity)[] lines)
    {
        var client = CreateClient(app);
        foreach (var (variant, quantity) in lines) await FetchPostAsync(client, "/sebet/elave", ("variantId", variant), ("quantity", quantity));
        return client;
    }

    /// <summary>Səhifədəki gizli sahələri olduğu kimi götürür, üstünə alıcının məlumatlarını və dəyişiklikləri yazır.</summary>
    private static async Task<Dictionary<string, string>> FormAsync(HttpClient client, params (string Key, string Value)[] changes)
    {
        var html = await client.GetStringAsync("/sifaris");
        var form = Regex.Match(html, "<form[^>]*id=\"checkoutForm\".*?</form>", RegexOptions.Singleline).Value;
        var fields = Regex.Matches(form, "<input[^>]*type=\"hidden\"[^>]*>").Select(m => m.Value)
            .ToDictionary(i => Regex.Match(i, "name=\"([^\"]*)\"").Groups[1].Value, i => Regex.Match(i, "value=\"([^\"]*)\"").Groups[1].Value);
        foreach (var (key, value) in new[]
        {
            ("FirstName", "Leyla"), ("LastName", "Əliyeva"), ("PhoneNumber", "050 123 45 67"), ("City", "Bakı"), ("Address", "Nizami küçəsi 10")
        }.Concat(changes)) fields[key] = value;
        return fields;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, Dictionary<string, string> form) => client.PostAsync("/sifaris", new FormUrlEncodedContent(form));

    private async Task<Order> OrderAsync(Dictionary<string, string> form)
    {
        await using var db = _database.CreateContext();
        var hash = SecretToken.Hash(form["Token"]);
        return await db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.StatusHistory).SingleAsync(o => o.AccessTokenHash == hash);
    }

    private async Task<int> StockAsync(int variant)
    {
        await using var db = _database.CreateContext();
        return (await db.ProductVariants.SingleAsync(v => v.Id == variant)).StockQuantity;
    }

    [DatabaseFact]
    public async Task Guest_order_uses_server_prices_and_takes_stock()
    {
        var v = await AddProductAsync(20.50m, 5, 5);
        var emails = new FakeEmailSender();
        using var app = Create(_database, emails);
        var client = await ShopperAsync(app, (v[0], 2), (v[1], 1));
        // Artıq sahələr (qiymət, sahib, status) nəzərə alınmır
        var form = await FormAsync(client, ("Email", "leyla@mail.az"), ("FirstName", "<b>Leyla</b>"), ("TotalAmount", "1"), ("Subtotal", "1"), ("UserId", Guid.NewGuid().ToString()), ("Status", "Delivered"));
        var response = await SendAsync(client, form);
        Assert.Equal("/sifaris/izle?token=" + form["Token"], response.Headers.Location?.ToString());

        var order = await OrderAsync(form);
        Assert.Equal((61.50m, 5m, 66.50m), (order.Subtotal, order.DeliveryFee, order.TotalAmount));
        Assert.Equal((OrderStatus.Pending, PaymentStatus.Pending, (Guid?)null, true), (order.Status, order.PaymentStatus, order.UserId, order.IsStockDeducted));
        Assert.Equal("+994501234567", order.PhoneNumber);
        Assert.Equal((OrderStatusChangeType.Created, StockEffect.Deducted, "Qonaq"), (order.StatusHistory[0].ChangeType, order.StatusHistory[0].StockEffect, order.StatusHistory[0].ChangedByName));
        Assert.Equal((3, 4), (await StockAsync(v[0]), await StockAsync(v[1])));
        await using var db = _database.CreateContext();
        Assert.Equal(new[] { -2, -1 }, await db.StockMovements.Where(m => m.OrderId == order.Id && m.Type == StockMovementType.Order).OrderBy(m => m.ProductVariantId).Select(m => m.QuantityChange).ToArrayAsync());
        Assert.Contains("Səbətiniz boşdur", await client.GetStringAsync("/sebet"));

        for (var i = 0; i < 50 && emails.Sent.IsEmpty; i++) await Task.Delay(50);
        var email = Assert.Single(emails.Sent);
        Assert.Equal("leyla@mail.az", email.To);
        Assert.Contains("https://magaza.test/sifaris/izle?token=" + form["Token"], email.Html);
        Assert.DoesNotContain("<b>Leyla", email.Html);
    }

    [DatabaseFact]
    public async Task Fake_orders_from_one_address_are_limited()
    {
        var v = await AddProductAsync(20, 10);
        using var app = Create(_database, null, ("RateLimit:OrdersPerHour", "2"));
        for (var i = 0; i < 3; i++)
        {
            var client = await ShopperAsync(app, (v[0], 1));
            var invalid = await SendAsync(client, await FormAsync(client, ("FirstName", ""))); // səhv doldurulan forma sayılmır
            Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
            var response = await SendAsync(client, await FormAsync(client));
            Assert.Equal(i < 2 ? HttpStatusCode.Redirect : HttpStatusCode.OK, response.StatusCode);
            if (i == 2) Assert.Contains("çox sayda sifariş", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }
        Assert.Equal(8, await StockAsync(v[0]));
    }

    [DatabaseFact]
    public async Task Order_opens_only_with_its_token()
    {
        var v = await AddProductAsync(20, 5);
        using var app = Create(_database);
        var client = await ShopperAsync(app, (v[0], 1));
        var form = await FormAsync(client);
        await SendAsync(client, form);
        var order = await OrderAsync(form);

        var stranger = CreateClient(app);
        var page = await stranger.GetAsync("/sifaris/izle?token=" + form["Token"]);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains(order.OrderNumber, html);
        Assert.Contains("noindex", html);
        Assert.DoesNotContain("Nizami", html); // ünvan və telefon linkdə görünmür
        Assert.DoesNotContain("501234567", html);
        Assert.True(page.Headers.CacheControl!.NoStore);
        foreach (var guess in new[] { "", order.OrderNumber, order.Id.ToString(), order.AccessTokenHash, order.CheckoutKey.ToString(), SecretToken.Create() })
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync("/sifaris/izle?token=" + guess)).StatusCode);
    }

    [DatabaseFact]
    public async Task Repeated_and_parallel_submits_create_one_order()
    {
        var v = await AddProductAsync(20, 9);
        using var app = Create(_database);
        var client = await ShopperAsync(app, (v[0], 2));
        var form = await FormAsync(client);
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(client, form)));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Redirect, r.StatusCode));
        Assert.Equal(HttpStatusCode.Redirect, (await SendAsync(client, form)).StatusCode);
        await OrderAsync(form);
        Assert.Equal(7, await StockAsync(v[0]));
    }

    [DatabaseFact]
    public async Task Last_items_are_not_oversold()
    {
        var v = await AddProductAsync(20, 3, 3);
        using var app = Create(_database);
        // Yarısı variantları əks sıra ilə əlavə edir: kilidlər bir-birini gözləyib dayanmamalıdır
        var buyers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async i =>
        {
            var client = await ShopperAsync(app, (v[i % 2], 1), (v[1 - i % 2], 1));
            return (Client: client, Form: await FormAsync(client));
        }));
        var responses = await Task.WhenAll(buyers.Select(b => SendAsync(b.Client, b.Form)));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Redirect));
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal((0, 0), (await StockAsync(v[0]), await StockAsync(v[1])));
    }

    [DatabaseFact]
    public async Task Changed_price_must_be_confirmed_again()
    {
        var v = await AddProductAsync(20, 5);
        using var app = Create(_database);
        var client = await ShopperAsync(app, (v[0], 1));
        var form = await FormAsync(client);
        await using var db = _database.CreateContext();
        (await db.Products.SingleAsync(p => p.Variants.Any(x => x.Id == v[0]))).Price = 25;
        await db.SaveChangesAsync();

        var html = await (await SendAsync(client, form)).Content.ReadAsStringAsync();
        Assert.Contains("dəyişib", html);
        Assert.Contains("value=\"Nizami küçəsi 10\"", WebUtility.HtmlDecode(html)); // yazılanlar itmir
        Assert.Contains("name=\"SeenSubtotal\" value=\"25.00\"", html);
        Assert.Equal(5, await StockAsync(v[0]));
        form["SeenSubtotal"] = "25.00";
        Assert.Equal(HttpStatusCode.Redirect, (await SendAsync(client, form)).StatusCode);
        Assert.Equal(30, (await OrderAsync(form)).TotalAmount);
    }

    [DatabaseFact]
    public async Task Delivery_fee_depends_on_city_and_threshold()
    {
        var v = await AddProductAsync(50, 9, 9);
        using var app = Create(_database);
        var region = await ShopperAsync(app, (v[0], 1));
        var form = await FormAsync(region, ("City", "Gəncə"), ("SeenDeliveryFee", "5.00"));
        Assert.Contains("dəyişib", await (await SendAsync(region, form)).Content.ReadAsStringAsync()); // 7 AZN əvəzinə 5 göndərilib
        form["SeenDeliveryFee"] = "7.00";
        await SendAsync(region, form);
        Assert.Equal(7, (await OrderAsync(form)).DeliveryFee);

        var large = await ShopperAsync(app, (v[1], 2));
        form = await FormAsync(large, ("City", "Gəncə"));
        await SendAsync(large, form);
        Assert.Equal((0m, 100m), ((await OrderAsync(form)).DeliveryFee, (await OrderAsync(form)).TotalAmount));
    }

    [DatabaseFact]
    public async Task Invalid_forms_create_nothing()
    {
        var v = await AddProductAsync(20, 5);
        using var app = Create(_database);
        var client = await ShopperAsync(app, (v[0], 1));
        foreach (var (key, value) in new[] { ("FirstName", ""), ("PhoneNumber", "123"), ("City", "Paris"), ("City", ""), ("Address", "a"), ("Email", "x"), ("PostalCode", "abc"), ("Note", new string('a', 201)), ("Token", "x"), ("SeenSubtotal", "") })
        {
            var response = await SendAsync(client, await FormAsync(client, (key, value)));
            Assert.True(response.StatusCode == HttpStatusCode.OK, key);
            Assert.True(Regex.IsMatch(await response.Content.ReadAsStringAsync(), "(field__error\"[^>]*|cart-notice\" role=\"alert\")>[^<\\s]"), key);
        }
        var form = await FormAsync(client);
        form.Remove("__RequestVerificationToken");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, form)).StatusCode);
        Assert.Equal(5, await StockAsync(v[0]));
        await using var db = _database.CreateContext();
        Assert.False(await db.OrderItems.AnyAsync(i => i.ProductVariantId == v[0]));
    }

    [DatabaseFact]
    public async Task Registered_customer_gets_a_prefilled_form_and_owns_the_order()
    {
        var v = await AddProductAsync(20, 5);
        using var app = Create(_database);
        var client = await ShopperAsync(app, (v[0], 1));
        var email = NewEmail();
        await RegisterAsync(client, email);
        Assert.Contains($"value=\"{email}\"", await client.GetStringAsync("/sifaris"));
        var form = await FormAsync(client);
        await SendAsync(client, form);
        await using var db = _database.CreateContext();
        Assert.Equal((await db.Users.SingleAsync(u => u.Email == email)).Id, (await OrderAsync(form)).UserId);
    }

    [DatabaseFact]
    public async Task Unavailable_line_is_left_in_the_cart()
    {
        var v = await AddProductAsync(20, 5, 5);
        using var app = Create(_database);
        var client = await ShopperAsync(app, (v[0], 1), (v[1], 1));
        await using var db = _database.CreateContext();
        (await db.ProductVariants.SingleAsync(x => x.Id == v[1])).IsActive = false;
        await db.SaveChangesAsync();
        var form = await FormAsync(client);
        await SendAsync(client, form);
        Assert.Equal(v[0], Assert.Single((await OrderAsync(form)).Items).ProductVariantId);
        Assert.Equal(new[] { v[1] }, await db.CartItems.Where(i => v.Contains(i.ProductVariantId)).Select(i => i.ProductVariantId).ToArrayAsync());
    }
}

/// <summary>Status servisi: keçidlər, stok, ödəniş, tarixçə, audit və admin səhifəsi.</summary>
public class OrderStatusTests : IClassFixture<BaseDatabaseFixture>
{
    private readonly BaseDatabaseFixture _database;

    public OrderStatusTests(BaseDatabaseFixture database) => _database = database;

    /// <summary>Bir ədəd satılıb, stokda 4 qalıb.</summary>
    private async Task<(int Order, int Variant, Guid Admin)> AddOrderAsync()
    {
        await using var db = _database.CreateContext();
        var variant = (await TestData.AddProductAsync(db, 20, 4)).Variants[0];
        var admin = new ApplicationUser { UserName = NewEmail(), FullName = "Admin Test", CreatedAt = DateTime.UtcNow };
        db.Users.Add(admin);
        return ((await TestData.AddOrderAsync(db, variant)).Id, variant, admin.Id);
    }

    private static async Task<uint> VersionAsync(ApplicationDbContext db, int order) => (await new OrderQueryService(db).GetDetailsAsync(order, default))!.Version;

    private async Task<OperationResult> ChangeAsync((int Order, int Variant, Guid Admin) o, OrderStatus target, string? reason = null, bool returned = false, uint? version = null)
    {
        await using var db = _database.CreateContext();
        return await new OrderStatusService(db, TestData.Emails(db)).ChangeAsync(o.Order, new OrderStatusForm
        {
            Target = target, Reason = reason, GoodsReturned = returned, Version = version ?? await VersionAsync(db, o.Order)
        }, o.Admin);
    }

    private async Task AssertStateAsync((int Order, int Variant, Guid Admin) o, OrderStatus status, PaymentStatus payment, int stock, int history, int audits)
    {
        await using var db = _database.CreateContext();
        var order = await db.Orders.SingleAsync(x => x.Id == o.Order);
        Assert.Equal((status, payment), (order.Status, order.PaymentStatus));
        Assert.Equal(stock, (await db.ProductVariants.SingleAsync(v => v.Id == o.Variant)).StockQuantity);
        Assert.Equal(history, await db.OrderStatusHistory.CountAsync(h => h.OrderId == o.Order));
        Assert.Equal(audits, await db.AuditLogs.CountAsync(a => a.EntityId == o.Order.ToString() && a.EntityType == nameof(Order)));
    }

    [Fact]
    public void Only_planned_transitions_are_allowed()
    {
        string Allowed(OrderStatus from) => string.Join(" ", Enum.GetValues<OrderStatus>().Select(to => OrderStatusRules.Classify(from, to)?.ToString()[..3] ?? "-"));
        // Sıra: Pending Confirmed Processing Shipped Delivered Cancelled
        Assert.Equal("- Tra - - - Can", Allowed(OrderStatus.Pending));
        Assert.Equal("Cor - Tra - - Can", Allowed(OrderStatus.Confirmed));
        Assert.Equal("Cor Cor - Tra - Can", Allowed(OrderStatus.Processing));
        Assert.Equal("Cor Cor Cor - Tra Can", Allowed(OrderStatus.Shipped));
        Assert.Equal("Cor Cor Cor Cor - -", Allowed(OrderStatus.Delivered));
        Assert.Equal("Reo - - - - -", Allowed(OrderStatus.Cancelled));
        Assert.Null(OrderStatusRules.Classify(OrderStatus.Pending, (OrderStatus)99));
    }

    [DatabaseFact]
    public async Task Delivery_takes_payment_and_correction_reverts_it()
    {
        var o = await AddOrderAsync();
        Assert.False((await ChangeAsync(o, OrderStatus.Shipped)).Succeeded); // addım buraxmaq olmaz
        foreach (var status in new[] { OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered }) Assert.True((await ChangeAsync(o, status)).Succeeded);
        await AssertStateAsync(o, OrderStatus.Delivered, PaymentStatus.Paid, 4, 5, 0);

        Assert.False((await ChangeAsync(o, OrderStatus.Cancelled, "x")).Succeeded);
        Assert.False((await ChangeAsync(o, OrderStatus.Processing, "  ")).Succeeded);
        Assert.True((await ChangeAsync(o, OrderStatus.Processing, " Səhv klik ")).Succeeded);
        await AssertStateAsync(o, OrderStatus.Processing, PaymentStatus.Pending, 4, 6, 1);

        await using var db = _database.CreateContext();
        var row = await db.OrderStatusHistory.Where(h => h.OrderId == o.Order).OrderBy(h => h.Id).LastAsync();
        Assert.Equal((OrderStatus.Delivered, OrderStatus.Processing, PaymentStatus.Paid, PaymentStatus.Pending), (row.FromStatus!.Value, row.ToStatus, row.FromPaymentStatus!.Value, row.ToPaymentStatus));
        Assert.Equal((OrderStatusChangeType.Correction, "Səhv klik", o.Admin, "Admin Test"), (row.ChangeType, row.Reason, row.ChangedByUserId!.Value, row.ChangedByName));
    }

    [DatabaseFact]
    public async Task Cancel_and_reopen_move_stock_exactly_once()
    {
        var o = await AddOrderAsync();
        Assert.False((await ChangeAsync(o, OrderStatus.Cancelled)).Succeeded);
        Assert.True((await ChangeAsync(o, OrderStatus.Cancelled, "Müştəri istədi")).Succeeded);
        await AssertStateAsync(o, OrderStatus.Cancelled, PaymentStatus.Pending, 5, 2, 0);
        Assert.False((await ChangeAsync(o, OrderStatus.Cancelled, "yenə")).Succeeded);
        Assert.True((await ChangeAsync(o, OrderStatus.Pending, "Fikrini dəyişdi")).Succeeded);
        await AssertStateAsync(o, OrderStatus.Pending, PaymentStatus.Pending, 4, 3, 1);
        await ChangeAsync(o, OrderStatus.Cancelled, "Son");

        await using (var db = _database.CreateContext())
        {
            (await db.ProductVariants.SingleAsync(v => v.Id == o.Variant)).StockQuantity = 0;
            await db.SaveChangesAsync();
        }
        Assert.Contains("stokda çatmır", (await ChangeAsync(o, OrderStatus.Pending, "Bərpa")).Error);
        await AssertStateAsync(o, OrderStatus.Cancelled, PaymentStatus.Pending, 0, 4, 1);
    }

    [DatabaseFact]
    public async Task Shipped_goods_return_to_stock_only_when_confirmed()
    {
        var o = await AddOrderAsync();
        foreach (var status in new[] { OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped }) await ChangeAsync(o, status);
        Assert.True((await ChangeAsync(o, OrderStatus.Cancelled, "Ünvanda yox idi")).Succeeded);
        await AssertStateAsync(o, OrderStatus.Cancelled, PaymentStatus.Pending, 4, 5, 1);

        // Mal qayıtmamış bərpa stoku ikinci dəfə çıxmır
        Assert.True((await ChangeAsync(o, OrderStatus.Pending, "Yenidən çatdırılır")).Succeeded);
        await AssertStateAsync(o, OrderStatus.Pending, PaymentStatus.Pending, 4, 6, 2);
        foreach (var status in new[] { OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped }) await ChangeAsync(o, status);
        await ChangeAsync(o, OrderStatus.Cancelled, "Yenə yox idi");

        async Task<OperationResult> ReturnAsync(string? reason)
        {
            await using var db = _database.CreateContext();
            return await new OrderStatusService(db, TestData.Emails(db)).ConfirmReturnAsync(o.Order, new OrderReturnForm { Reason = reason, Version = await VersionAsync(db, o.Order) }, o.Admin);
        }
        Assert.False((await ReturnAsync(null)).Succeeded);
        Assert.True((await ReturnAsync("Anbara çatdı")).Succeeded);
        Assert.False((await ReturnAsync("təkrar")).Succeeded);
        await AssertStateAsync(o, OrderStatus.Cancelled, PaymentStatus.Pending, 5, 11, 4);
    }

    [DatabaseFact]
    public async Task Parallel_changes_from_the_same_page_apply_once()
    {
        var o = await AddOrderAsync();
        uint version;
        await using (var db = _database.CreateContext()) version = await VersionAsync(db, o.Order);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ChangeAsync(o, OrderStatus.Cancelled, "Ləğv", version: version)));
        Assert.Equal(1, results.Count(r => r.Succeeded));
        await AssertStateAsync(o, OrderStatus.Cancelled, PaymentStatus.Pending, 5, 2, 0);
    }

    [DatabaseFact]
    public async Task Admin_manages_orders_and_others_cannot()
    {
        var o = await AddOrderAsync();
        using var app = Create(_database, null, ("Admin:Email", "admin@mail.az"), ("Admin:Password", "uzun-admin-parolu"));
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        var page = "/admin/sifarisler/" + o.Order;

        var customer = CreateClient(app);
        await RegisterAsync(customer, NewEmail());
        foreach (var client in new[] { CreateClient(app), customer })
        {
            foreach (var url in new[] { "/admin/sifarisler", page }) Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
            var denied = await FetchPostAsync(client, page + "/status", ("Target", "Confirmed"), ("Version", 0));
            Assert.NotEqual(HttpStatusCode.OK, denied.StatusCode);
            Assert.DoesNotContain(page, denied.Headers.Location?.AbsolutePath ?? "");
        }
        await AssertStateAsync(o, OrderStatus.Pending, PaymentStatus.Pending, 4, 1, 0);

        var admin = CreateClient(app);
        await LoginAsync(admin, "admin@mail.az", "uzun-admin-parolu", "/admin");
        string number;
        await using (var db = _database.CreateContext()) number = (await db.Orders.SingleAsync(x => x.Id == o.Order)).OrderNumber;
        foreach (var query in new[] { "", "?q=" + number, "?q=050+123+45+67", "?customer=qonaq", "?status=Pending", $"?from={DateTime.UtcNow.AddDays(-1):yyyy-MM-dd}&to={DateTime.UtcNow.AddDays(1):yyyy-MM-dd}" })
            Assert.Contains(number, await admin.GetStringAsync("/admin/sifarisler" + query));
        foreach (var query in new[] { "?q=yoxdur", "?q=%25", "?customer=hesab", "?status=Shipped", "?to=2020-01-01" })
            Assert.DoesNotContain(number, await admin.GetStringAsync("/admin/sifarisler" + query));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin/sifarisler?status=abc&from=abc&to=9999-12-31&page=-1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/sifarisler/999999")).StatusCode);

        var version = Regex.Match(await admin.GetStringAsync(page), "name=\"Version\" value=\"(\\d+)\"").Groups[1].Value;
        await PostAsync(admin, page + "/status", new { Target = "Confirmed", Version = version, Reason = "<script>x</script>" }, page);
        var html = await admin.GetStringAsync(page);
        Assert.Contains("Status dəyişdi.", html);
        Assert.DoesNotContain("<script>x", html);
        await AssertStateAsync(o, OrderStatus.Confirmed, PaymentStatus.Pending, 4, 2, 0);
        await PostAsync(admin, page + "/status", new { Target = "Processing", Version = version }, page); // köhnə səhifə
        Assert.Contains("başqa admin dəyişib", await admin.GetStringAsync(page));
        await PostAsync(admin, page + "/status", new { Target = "99", Version = version }, page);
        await AssertStateAsync(o, OrderStatus.Confirmed, PaymentStatus.Pending, 4, 2, 0);
    }
}
