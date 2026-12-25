using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Services.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FashionStore.Tests;

public class AccountTests : IClassFixture<DatabaseFixture>
{
    private const string Password = "test-Parol-1";
    private readonly DatabaseFixture _database;

    public AccountTests(DatabaseFixture database) => _database = database;

    private sealed class FakeEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> Sent { get; } = new();

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Sent.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    // "Testing" mühitində User Secrets oxunmur, baza da açıq şəkildə əvəzlənir: testlər real bazaya çata bilməz
    private WebApplicationFactory<Program> CreateApp(FakeEmailSender? emails = null, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string> { ["Site:BaseUrl"] = "https://magaza.test", ["RateLimit:AccountFormsPerMinute"] = "1000" }
                    .Concat(settings.ToDictionary(s => s.Key, s => s.Value)).GroupBy(p => p.Key).Select(g => g.Last())));
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped(_ => _database.CreateContext());
                services.AddSingleton<IEmailSender>(emails ?? new FakeEmailSender());
            });
        });

    private static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object fields, string? formPage = null)
    {
        var html = await client.GetStringAsync(formPage ?? url);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var values = fields.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(fields)?.ToString() ?? "");
        values["__RequestVerificationToken"] = token;
        return await client.PostAsync(url, new FormUrlEncodedContent(values));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@mail.az";

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email, string returnUrl = "") => PostAsync(client, "/hesab/qeydiyyat", new
    {
        FirstName = "Aysel", LastName = "Məmmədova", Email = email, PhoneNumber = "050 123 45 67", Password, ConfirmPassword = Password, ReturnUrl = returnUrl
    });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, string returnUrl = "") =>
        PostAsync(client, "/hesab/giris", new { Email = email, Password = password, ReturnUrl = returnUrl });

    [DatabaseFact]
    public async Task Register_logout_login_flow()
    {
        using var app = CreateApp();
        var client = CreateClient(app);
        var email = NewEmail();

        var anonymous = await client.GetAsync("/hesab");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/hesab/giris?returnUrl=", anonymous.Headers.Location!.ToString());

        var registered = await RegisterAsync(client, email);
        Assert.Equal("/hesab", registered.Headers.Location?.ToString());
        var cookie = registered.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("fs.auth=")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Contains("Aysel Məmmədova", await client.GetStringAsync("/hesab"));

        await using (var db = _database.CreateContext())
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            Assert.Equal("+994501234567", user.PhoneNumber);
            Assert.DoesNotContain(Password, user.PasswordHash);
            var role = await db.UserRoles.Where(r => r.UserId == user.Id).Join(db.Roles, r => r.RoleId, r => r.Id, (_, r) => r.Name).SingleAsync();
            Assert.Equal(Roles.Customer, role);
        }

        await PostAsync(client, "/hesab/cixis", new { }, "/hesab");
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/hesab")).StatusCode);
        Assert.Equal("/sebet", (await LoginAsync(client, email, Password, "/sebet")).Headers.Location?.ToString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hesab")).StatusCode);
    }

    [DatabaseFact]
    public async Task Server_validates_even_without_browser_checks()
    {
        using var app = CreateApp();
        var response = await PostAsync(CreateClient(app), "/hesab/qeydiyyat", new
        {
            FirstName = "<script>x</script>", LastName = "", Email = "yanlis", PhoneNumber = "123", Password = "qisa", ConfirmPassword = "basqa"
        });
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        foreach (var error in new[] { "Ən azı 2 hərf", "E-poçtu düzgün", "Nömrəni düzgün", "ən azı 8 simvol olmalıdır", "Şifrələr eyni deyil" }) Assert.Contains(error, html);
        Assert.DoesNotContain("<script>x", html);
        Assert.DoesNotContain("value=\"qisa\"", html);
    }

    [DatabaseFact]
    public async Task Duplicate_email_is_rejected_even_in_parallel()
    {
        using var app = CreateApp();
        var email = NewEmail();
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => RegisterAsync(CreateClient(app), i % 2 == 0 ? email : email.ToUpperInvariant())));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Redirect));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        await using var db = _database.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == email.ToUpperInvariant()));
    }

    [DatabaseFact]
    public async Task Login_does_not_reveal_reason_and_locks_after_five_failures()
    {
        using var app = CreateApp();
        var email = NewEmail();
        await RegisterAsync(CreateClient(app), email);
        var client = CreateClient(app);

        static string Error(string html) => Regex.Match(html, "data-error-for=\"Password\">([^<]+)<").Groups[1].Value;
        var unknown = Error(await (await LoginAsync(client, NewEmail(), "sehv-parol")).Content.ReadAsStringAsync());
        Assert.NotEmpty(unknown);
        for (var i = 0; i < 5; i++) Assert.Equal(unknown, Error(await (await LoginAsync(client, email, "sehv-parol")).Content.ReadAsStringAsync()));
        // Düzgün şifrə belə bağlı hesabı açmır və eyni mətn göstərilir
        Assert.Equal(unknown, Error(await (await LoginAsync(client, email, Password)).Content.ReadAsStringAsync()));
    }

    [DatabaseFact]
    public async Task Deactivated_user_cannot_sign_in()
    {
        using var app = CreateApp();
        var email = NewEmail();
        await RegisterAsync(CreateClient(app), email);
        await using (var db = _database.CreateContext())
        {
            (await db.Users.SingleAsync(u => u.Email == email)).IsActive = false;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
    }

    [DatabaseFact]
    public async Task Return_url_cannot_leave_the_site()
    {
        using var app = CreateApp();
        var email = NewEmail();
        await RegisterAsync(CreateClient(app), email);
        foreach (var url in new[] { "https://pis.example", "//pis.example", "/\\pis.example" })
            Assert.Equal("/hesab", (await LoginAsync(CreateClient(app), email, Password, url)).Headers.Location?.ToString());
    }

    [DatabaseFact]
    public async Task Forms_require_antiforgery_token()
    {
        using var app = CreateApp();
        var client = CreateClient(app);
        foreach (var url in new[] { "/hesab/giris", "/hesab/qeydiyyat", "/hesab/cixis", "/hesab/sifre-berpasi", "/hesab/yeni-sifre" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "a@b.az" }))).StatusCode);
    }

    [DatabaseFact]
    public async Task Password_reset_link_works_once_and_ignores_host_header()
    {
        var emails = new FakeEmailSender();
        using var app = CreateApp(emails);
        var client = CreateClient(app);
        var email = NewEmail();
        await RegisterAsync(CreateClient(app), email);

        // Hesab olmayanda cavab eynidir, məktub isə getmir
        var missing = await (await PostAsync(client, "/hesab/sifre-berpasi", new { Email = NewEmail() })).Content.ReadAsStringAsync();
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "pis.example");
        var sent = await (await PostAsync(client, "/hesab/sifre-berpasi", new { Email = email })).Content.ReadAsStringAsync();
        Assert.Contains("hesab varsa, link göndərildi", missing);
        Assert.Contains("hesab varsa, link göndərildi", sent);
        for (var i = 0; i < 50 && emails.Sent.IsEmpty; i++) await Task.Delay(50);
        var message = Assert.Single(emails.Sent);
        Assert.Equal(email, message.To);

        var link = new Uri(WebUtility.HtmlDecode(Regex.Match(message.Html, "href=\"([^\"]+)\"").Groups[1].Value));
        Assert.Equal("magaza.test", link.Host);
        var query = System.Web.HttpUtility.ParseQueryString(link.Query);
        Task<HttpResponseMessage> ResetAsync(string password, string? token = null) => PostAsync(client, "/hesab/yeni-sifre",
            new { UserId = query["userId"], Token = token ?? query["token"], Password = password, ConfirmPassword = password }, link.PathAndQuery);

        Assert.Equal(HttpStatusCode.OK, (await ResetAsync("yeni-Parol-22", "saxta!")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await ResetAsync("yeni-Parol-22")).StatusCode);
        Assert.Contains("artıq istifadə olunub", await (await ResetAsync("basqa-Parol-33")).Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(CreateClient(app), email, "yeni-Parol-22")).StatusCode);
    }

    [DatabaseFact]
    public async Task Too_many_attempts_from_one_address_are_blocked()
    {
        using var app = CreateApp(null, ("RateLimit:AccountFormsPerMinute", "3"));
        var client = CreateClient(app);
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, NewEmail(), "sehv-parol")).StatusCode);
        var blocked = await LoginAsync(client, NewEmail(), "sehv-parol");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Contains("Çox sayda cəhd", await blocked.Content.ReadAsStringAsync());
    }

    [DatabaseFact]
    public async Task Admin_seed_is_idempotent_and_never_promotes_a_customer()
    {
        var email = NewEmail();
        var customer = NewEmail();
        async Task<string> SeedAsync(string address, string password)
        {
            using var app = CreateApp(null, ("Admin:Email", address), ("Admin:Password", password));
            if (address == customer) await RegisterAsync(CreateClient(app), customer);
            using var scope = app.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        }

        Assert.Equal("Admin yaradıldı.", await SeedAsync(email, "uzun-admin-parolu"));
        Assert.Contains("artıq var", await SeedAsync(email, "basqa-admin-parolu"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(NewEmail(), "qisa"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(customer, "uzun-admin-parolu"));

        await using var db = _database.CreateContext();
        var admins = await db.UserRoles.Join(db.Roles, r => r.RoleId, r => r.Id, (u, r) => new { u.UserId, r.Name })
            .Where(x => x.Name == Roles.Admin).Join(db.Users, x => x.UserId, u => u.Id, (_, u) => u.Email).ToListAsync();
        Assert.Equal(new[] { email }, admins);
    }
}
