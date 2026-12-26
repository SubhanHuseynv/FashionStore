using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Əlaqə formu, xəbər bülleteni və onların admin ekranları.</summary>
public class InboxTests : IAsyncLifetime
{
    private const string AdminPassword = "uzun-admin-parolu";
    private readonly BaseDatabaseFixture _database = new();

    public Task InitializeAsync() => _database.InitializeAsync();
    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task<HttpClient> LoginAdminAsync(WebApplicationFactory<Program> app)
    {
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        var admin = CreateClient(app);
        await LoginAsync(admin, "admin@mail.az", AdminPassword, "/admin");
        return admin;
    }

    private WebApplicationFactory<Program> StartWithAdmin() => Create(_database, null, ("Admin:Email", "admin@mail.az"), ("Admin:Password", AdminPassword));

    private async Task<List<ContactMessage>> MessagesAsync()
    {
        await using var db = _database.CreateContext();
        return await db.ContactMessages.OrderBy(m => m.Id).ToListAsync();
    }

    private async Task<List<string>> SubscribersAsync()
    {
        await using var db = _database.CreateContext();
        return await db.NewsletterSubscribers.OrderBy(s => s.Id).Select(s => s.Email).ToListAsync();
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string name, string email, string message, string website = "") =>
        PostAsync(client, "/elaqe", new { Name = name, Email = email, Message = message, Website = website });

    [DatabaseFact]
    public async Task Contact_message_is_validated_and_stored_once()
    {
        using var app = Create(_database);
        var client = CreateClient(app);
        foreach (var (name, email, message) in new[]
        {
            ("A", "a@mail.az", "Kifayət qədər uzun mətn"), (new string('a', 61), "a@mail.az", "Kifayət qədər uzun mətn"), ("Aysel", "yox", "Kifayət qədər uzun mətn"),
            ("Aysel", "a@mail.az", "qısa"), ("Aysel", "a@mail.az", "   qısa        "), ("Aysel", "a@mail.az", new string('a', 1001)), ("Aysel", "a@mail.az", "icazəsiz \u0001 simvol"), ("Ay\nsel", "a@mail.az", "Kifayət qədər uzun mətn")
        }) Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, name, email, message)).StatusCode);
        var html = WebUtility.HtmlDecode(await (await SendAsync(client, "Aysel", "yox", "Yazdığım mətn itmir")).Content.ReadAsStringAsync());
        foreach (var text in new[] { "E-poçtu düzgün yazın", "Yazdığım mətn itmir", "value=\"Aysel\"" }) Assert.Contains(text, html);
        await SendAsync(client, "Bot", "bot@mail.az", "Mənim saytıma baxın", "http://spam.example");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/elaqe", new FormUrlEncodedContent(new Dictionary<string, string> { ["Name"] = "Aysel", ["Email"] = "a@mail.az", ["Message"] = "Tokensiz göndərilən mətn" }))).StatusCode);
        Assert.Empty(await MessagesAsync());

        // 1000 simvol brauzerdən \r\n ilə daha uzun gəlir
        var longText = string.Join("\r\n", Enumerable.Repeat(new string('a', 99), 10));
        var response = await SendAsync(client, " Aysel ", "Aysel@Mail.az", longText);
        Assert.Equal("/elaqe#contactForm", response.Headers.Location?.ToString());
        Assert.Contains("mesajınız göndərildi", WebUtility.HtmlDecode(await client.GetStringAsync("/elaqe")));
        await SendAsync(client, "Aysel", "aysel@mail.az", longText); // ikinci klik
        var saved = Assert.Single(await MessagesAsync());
        Assert.Equal(("Aysel", "aysel@mail.az", 999, false), (saved.Name, saved.Email, saved.Message.Length, saved.IsRead));
        await SendAsync(client, "Aysel", "aysel@mail.az", "Başqa bir sualım da var");
        Assert.Equal(2, (await MessagesAsync()).Count);
    }

    [DatabaseFact]
    public async Task Store_is_notified_about_new_messages()
    {
        var emails = new FakeEmailSender();
        using var app = Create(_database, emails);
        var client = CreateClient(app);
        async Task WaitAsync(int count)
        {
            for (var i = 0; i < 100 && emails.Sent.Count < count; i++) await Task.Delay(20);
            await Task.Delay(100); // artıq məktub da görünsün
            Assert.Equal(count, emails.Sent.Count);
        }

        await SendAsync(client, "Aysel", "a@mail.az", "Ünvan hələ yazılmayıb");
        await WaitAsync(0);
        await using (var db = _database.CreateContext())
        {
            (await db.StoreSettings.SingleAsync()).ContactEmail = "magaza@mail.az";
            await db.SaveChangesAsync();
        }
        await app.Services.GetRequiredService<StoreContext>().ReloadAsync();

        await SendAsync(client, "<b>Aysel</b>", "aysel@mail.az", "Salam\r\n<script>x</script>");
        await SendAsync(client, "<b>Aysel</b>", "aysel@mail.az", "Salam\r\n<script>x</script>"); // təkrar klik
        await SendAsync(client, "Bot", "bot@mail.az", "Mənim saytıma baxın", "x");
        await SendAsync(client, "Aysel", "yox", "Səhv ünvanlı mesaj");
        await WaitAsync(1);
        var email = emails.Sent.Single();
        Assert.Equal(("magaza@mail.az", "Saytdan yeni mesaj", "aysel@mail.az"), (email.To, email.Subject, email.ReplyTo));
        Assert.Contains("Salam<br>&lt;script&gt;", email.Html);
        Assert.DoesNotContain("<script>", email.Html);
        Assert.DoesNotContain("<b>Aysel", email.Html);
        Assert.Contains("https://magaza.test/admin/mesajlar", email.Html);

        // Saatlıq hədd: mesajlar saxlanır, amma 20-cidən sonra məktub getmir
        for (var i = 0; i < 20; i++) await SendAsync(client, "Aysel", "aysel@mail.az", $"Mesaj nömrəsi {i}");
        await WaitAsync(19);
        Assert.Equal(22, (await MessagesAsync()).Count);
    }

    [DatabaseFact]
    public async Task Newsletter_works_with_and_without_javascript()
    {
        using var app = Create(_database);
        var client = CreateClient(app);
        var bodies = new List<string>();
        foreach (var email in new[] { "Aysel@Mail.az", "aysel@mail.az" })
            bodies.Add(await (await FetchPostAsync(client, "/bulleten", ("Email", email))).Content.ReadAsStringAsync());
        Assert.Contains("\"succeeded\":true", bodies[0]);
        Assert.Equal(bodies[0], bodies[1]); // ünvanın siyahıda olduğu bilinmir
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => FetchPostAsync(client, "/bulleten", ("Email", "bir@mail.az"))));
        foreach (var email in new[] { "", "yox", new string('a', 250) + "@mail.az" })
            Assert.Contains("\"succeeded\":false", await (await FetchPostAsync(client, "/bulleten", ("Email", email))).Content.ReadAsStringAsync());
        await FetchPostAsync(client, "/bulleten", ("Email", "bot@mail.az"), ("Website", "x"));
        Assert.Equal(new[] { "aysel@mail.az", "bir@mail.az" }, await SubscribersAsync());

        Task<HttpResponseMessage> FormAsync(string email, string returnUrl) => PostAsync(client, "/bulleten", new { Email = email, ReturnUrl = returnUrl }, "/magaza");
        Assert.Equal("/magaza?sale=true#newsletterForm", (await FormAsync("iki@mail.az", "/magaza?sale=true")).Headers.Location?.ToString());
        Assert.Contains("abunəliyiniz qeydə alındı", WebUtility.HtmlDecode(await client.GetStringAsync("/magaza")));
        await FormAsync("yox", "/");
        Assert.Contains("E-poçtu düzgün yazın", WebUtility.HtmlDecode(await client.GetStringAsync("/")));
        foreach (var url in new[] { "https://evil.example", "//evil.example", "/\\evil.example", "" })
            Assert.Equal("/#newsletterForm", (await FormAsync("iki@mail.az", url)).Headers.Location?.ToString());
        Assert.Equal(3, (await SubscribersAsync()).Count);
    }

    [DatabaseFact]
    public async Task Admin_reads_and_deletes_messages()
    {
        using var app = StartWithAdmin();
        var guest = CreateClient(app);
        await SendAsync(guest, "<b>Aysel</b>", "a&bcc=x@mail.az", "Salam <script>alert(1)</script>");
        var admin = await LoginAdminAsync(app);
        var html = await admin.GetStringAsync("/admin/mesajlar");
        Assert.DoesNotContain("<script>alert", html);
        Assert.DoesNotContain("<b>Aysel", html);
        Assert.Contains("mailto:a%26bcc%3Dx%40mail.az", html);
        Assert.Contains("sidebar__count\">1<", html);

        var message = (await MessagesAsync()).Single();
        var url = "/admin/mesajlar/" + message.Id;
        foreach (var client in new[] { guest, admin }) // qonaq dəyişə bilmir
        {
            await FetchPostAsync(client, url, ("IsRead", true));
            Assert.Equal(client == admin, (await MessagesAsync()).Single().IsRead);
        }
        html = await admin.GetStringAsync("/admin/mesajlar");
        Assert.Contains("Oxunmamış mesaj yoxdur", WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("sidebar__count", html);
        Assert.Contains("Oxunub", await admin.GetStringAsync("/admin/mesajlar?all=true"));

        await FetchPostAsync(guest, url + "/sil");
        Assert.Single(await MessagesAsync());
        await FetchPostAsync(admin, url + "/sil");
        await FetchPostAsync(admin, url + "/sil"); // ikinci dəfə xəta bildirir, qeyd yaratmır
        Assert.Contains("Mesaj tapılmadı", WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/mesajlar")));
        Assert.Empty(await MessagesAsync());
        await using var db = _database.CreateContext();
        var log = await db.AuditLogs.SingleAsync(a => a.Action == "ContactMessageDeleted");
        Assert.Null(log.Details);
    }

    [DatabaseFact]
    public async Task Admin_exports_and_deletes_subscribers()
    {
        using var app = StartWithAdmin();
        var guest = CreateClient(app);
        foreach (var email in new[] { "aysel@mail.az", "=cmd|x@mail.az", "a\"b,c@mail.az" }) await FetchPostAsync(guest, "/bulleten", ("Email", email));
        Assert.NotEqual(HttpStatusCode.OK, (await FetchPostAsync(guest, "/admin/abuneciler/csv")).StatusCode);

        var admin = await LoginAdminAsync(app);
        var response = await PostAsync(admin, "/admin/abuneciler/csv", new { }, "/admin/abuneciler");
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var lines = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync()).TrimStart('\uFEFF').Split("\r\n");
        Assert.Equal("Email,SubscribedAt", lines[0]);
        Assert.Matches("^\"aysel@mail.az\",\\d{4}-\\d\\d-\\d\\d \\d\\d:\\d\\d$", lines[1]);
        Assert.StartsWith("\"'=cmd|x@mail.az\",", lines[2]);
        Assert.StartsWith("\"a\"\"b,c@mail.az\",", lines[3]);

        var html = await admin.GetStringAsync("/admin/abuneciler?q=AYSEL");
        Assert.DoesNotContain("cmd", html);
        var id = Regex.Match(html, "/admin/abuneciler/(\\d+)/sil").Groups[1].Value;
        await PostAsync(admin, $"/admin/abuneciler/{id}/sil", new { }, "/admin/abuneciler");
        Assert.DoesNotContain("aysel@mail.az", await SubscribersAsync());
        await using var db = _database.CreateContext();
        var logs = await db.AuditLogs.OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { "SubscribersExported", "SubscriberDeleted" }, logs.Select(a => a.Action));
        Assert.DoesNotContain(logs, a => a.Details?.Contains('@') == true);
    }

    [DatabaseFact]
    public async Task Forms_are_rate_limited()
    {
        using var app = Create(_database, null, ("RateLimit:AccountFormsPerMinute", "2"));
        var client = CreateClient(app);
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++) codes.Add((await FetchPostAsync(client, "/bulleten", ("Email", $"a{i}@mail.az"))).StatusCode);
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests }, codes);
        Assert.Equal(2, (await SubscribersAsync()).Count);
    }
}
