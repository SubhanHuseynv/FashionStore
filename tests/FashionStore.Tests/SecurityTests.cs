using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Data;
using FashionStore.Data.Seed;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Services.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Bütün ünvanlar üzrə icazə və CSRF, sui-istifadə hədləri, şifrə hash-i və Host yoxlaması.</summary>
public class SecurityTests : IClassFixture<BaseDatabaseFixture>
{
    private const string AdminPassword = "uzun-admin-parolu";
    private readonly BaseDatabaseFixture _database;

    public SecurityTests(BaseDatabaseFixture database) => _database = database;

    private WebApplicationFactory<Program> Start(string adminEmail, params (string, string)[] settings) =>
        Create(_database, null, settings.Append(("Admin:Email", adminEmail)).Append(("Admin:Password", AdminPassword)).ToArray());

    private static async Task<HttpClient> LoginAdminAsync(WebApplicationFactory<Program> app, string email)
    {
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        var client = CreateClient(app);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(client, email, AdminPassword)).StatusCode);
        return client;
    }

    private static HttpContent NoToken() => new FormUrlEncodedContent(new Dictionary<string, string> { ["x"] = "1" });

    /// <summary>Siyahı routing-dən götürülür: sonradan əlavə olunan səhifə də avtomatik yoxlanır.</summary>
    [DatabaseFact]
    public async Task Every_admin_url_is_closed_and_every_post_needs_a_csrf_token()
    {
        var adminEmail = NewEmail();
        using var app = Start(adminEmail, ("RateLimit:CartChangesPerMinute", "1000"));
        var (anonymous, customer) = (CreateClient(app), CreateClient(app));
        await RegisterAsync(customer, NewEmail());
        var admin = await LoginAdminAsync(app, adminEmail);

        var endpoints = app.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.Contains("xeta") == false)
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(m => (Method: m,
                Url: "/" + Regex.Replace(Regex.Replace(e.RoutePattern.RawText!.TrimStart('/'), @"\{slug[^/]*\}", "x"), @"\{id:guid\}|\{[^}]+\}", p => p.Value.Contains("guid") ? Guid.NewGuid().ToString() : "1"))))
            .Distinct().ToList();
        Assert.True(endpoints.Count(e => e.Url.StartsWith("/admin")) > 50);
        Assert.Contains(endpoints, e => e == ("POST", "/sifaris"));

        foreach (var (method, url) in endpoints)
        {
            Task<HttpResponseMessage> SendAsync(HttpClient client) => client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = method == "POST" ? NoToken() : null });
            if (url.StartsWith("/admin"))
            {
                Assert.Equal((url, "/hesab/giris"), (url, (await SendAsync(anonymous)).Headers.Location?.AbsolutePath));
                Assert.Equal((url, "/xeta/403"), (url, (await SendAsync(customer)).Headers.Location?.AbsolutePath));
            }
            if (method == "POST") Assert.Equal((url, HttpStatusCode.BadRequest), (url, (await SendAsync(admin)).StatusCode));
        }
    }

    [DatabaseFact]
    public async Task Password_reset_emails_to_one_account_are_limited()
    {
        var emails = new FakeEmailSender();
        using var app = Create(_database, emails);
        var (first, second) = (NewEmail(), NewEmail());
        foreach (var email in new[] { first, second }) await RegisterAsync(CreateClient(app), email);
        var client = CreateClient(app);
        for (var i = 0; i < 5; i++)
        {
            var response = await PostAsync(client, "/hesab/sifre-berpasi", new { Email = first });
            Assert.Contains("hesab varsa, link göndərildi", await response.Content.ReadAsStringAsync()); // hədd bildirilmir
        }
        await PostAsync(client, "/hesab/sifre-berpasi", new { Email = second }); // başqa hesaba təsir etmir
        for (var i = 0; i < 100 && emails.Sent.All(m => m.To != second); i++) await Task.Delay(50);
        Assert.Equal((3, 1), (emails.Sent.Count(m => m.To == first), emails.Sent.Count(m => m.To == second)));
    }

    [Fact]
    public void Passwords_are_hashed_with_the_recommended_cost()
    {
        var services = new ServiceCollection().AddStoreIdentity(Microsoft.AspNetCore.Http.CookieSecurePolicy.Always).BuildServiceProvider();
        Assert.Equal(600_000, services.GetRequiredService<IOptions<PasswordHasherOptions>>().Value.IterationCount);
    }

    [DatabaseFact]
    public async Task Old_password_hash_is_upgraded_at_the_next_login()
    {
        var email = NewEmail();
        async Task<string> HashAsync()
        {
            await using var db = _database.CreateContext();
            return await db.Users.Where(u => u.Email == email).Select(u => u.PasswordHash).SingleAsync() ?? "";
        }
        using (var old = Create(_database)) await RegisterAsync(CreateClient(old), email);
        var before = await HashAsync();
        using var app = Create(_database).WithWebHostBuilder(b => b.ConfigureTestServices(s => s.Configure<PasswordHasherOptions>(o => o.IterationCount = 5_000)));
        var client = CreateClient(app);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(client, email, Password)).StatusCode);
        Assert.NotEqual(before, await HashAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hesab")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
    }

    [DatabaseTheory]
    [InlineData("magaza.test", HttpStatusCode.OK)]
    [InlineData("www.magaza.test", HttpStatusCode.OK)]
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    [InlineData("magaza.test.evil.example", HttpStatusCode.BadRequest)]
    public async Task Only_the_store_domain_is_served(string host, HttpStatusCode expected)
    {
        using var app = Create(_database);
        var request = new HttpRequestMessage(HttpMethod.Get, "/elaqe");
        request.Headers.Host = host;
        Assert.Equal(expected, (await CreateClient(app).SendAsync(request)).StatusCode);
    }

    [DatabaseFact]
    public async Task Price_and_campaign_changes_leave_an_audit_record()
    {
        var adminEmail = NewEmail();
        using var app = Start(adminEmail);
        var admin = await LoginAdminAsync(app, adminEmail);
        Product product;
        await using (var db = _database.CreateContext())
        {
            var id = Guid.NewGuid().ToString("N")[..10];
            product = await TestData.AddAdminProductAsync(db, new Category { Name = id, Slug = id }, new Size { Name = id }, new Color { Name = id, Slug = id, HexCode = "#000000" }, id);
        }
        async Task SaveProductAsync(string name, decimal price)
        {
            var page = await admin.GetStringAsync($"/admin/mehsullar/{product.Id}");
            var version = Regex.Match(page, "name=\"Version\"[^>]*value=\"(\\d+)\"").Groups[1].Value;
            var response = await PostAsync(admin, $"/admin/mehsullar/{product.Id}", new { Name = name, Description = "Mətn", Price = price, CategoryId = product.CategoryId, product.Gender, Version = version });
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
        await SaveProductAsync("Yeni ad", product.Price); // qiymət dəyişmir: qeyd yoxdur
        await SaveProductAsync("Yeni ad", product.Price + 5);
        var form = new { Name = "Yay", DiscountType = "Percentage", DiscountValue = 10, StartsAt = "2026-01-01T00:00", EndsAt = "2026-02-01T00:00", IsActive = true, ProductIds = product.Id };
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(admin, "/admin/kampaniyalar/yeni", form)).StatusCode);

        await using var check = _database.CreateContext();
        var campaign = await check.Campaigns.SingleAsync();
        await PostAsync(admin, $"/admin/kampaniyalar/{campaign.Id}/sil", new { }, "/admin/kampaniyalar");
        var logs = await check.AuditLogs.OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(new[] { ("ProductPriceChanged", product.Id.ToString()), ("CampaignCreated", campaign.Id.ToString()), ("CampaignDeleted", campaign.Id.ToString()) }, logs.Select(l => (l.Action, l.EntityId)));
        Assert.All(logs, l => Assert.NotNull(l.UserId));
    }
}
