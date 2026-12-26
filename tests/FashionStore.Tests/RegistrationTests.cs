using System.Net;
using System.Text.RegularExpressions;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Services;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>E-poçtun təsdiqi, hesabın olub-olmamasının gizlədilməsi, admin sessiyası və axtarış həddi.</summary>
public class RegistrationTests : IClassFixture<BaseDatabaseFixture>
{
    private readonly BaseDatabaseFixture _database;

    public RegistrationTests(BaseDatabaseFixture database) => _database = database;

    private async Task<ApplicationUser?> UserAsync(string email)
    {
        await using var db = _database.CreateContext();
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email);
    }

    private static async Task<string> PageAsync(HttpResponseMessage response, string email)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(response.Headers, h => h.Key == "Set-Cookie" && h.Value.Any(c => c.StartsWith("fs.auth=")));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).Replace(email, "ÜNVAN");
        return Regex.Replace(html, "(data-token|value)=\"CfDJ[^\"]+\"", "");
    }

    [DatabaseFact]
    public async Task Account_works_only_after_the_emailed_link_and_the_password()
    {
        using var app = Create(_database);
        var (client, email) = (CreateClient(app), NewEmail());
        Assert.Contains("E-poçtunuzu yoxlayın", await PageAsync(await SubmitRegistrationAsync(client, email, "/sebet"), email));
        Assert.False((await UserAsync(email))!.EmailConfirmed);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/hesab")).StatusCode);

        var link = await ConfirmationLinkAsync(email);
        await client.GetAsync(link); // poçt proqramı linki özü açsa, heç nə dəyişmir
        Assert.False((await UserAsync(email))!.EmailConfirmed);
        Assert.Contains("Şifrə yanlışdır", WebUtility.HtmlDecode(await (await ConfirmAsync(client, link, "basqa-Parol-1")).Content.ReadAsStringAsync()));
        Assert.Contains("Yenidən qeydiyyat", WebUtility.HtmlDecode(await (await ConfirmAsync(client, link.Replace("token=", "token=x"), Password)).Content.ReadAsStringAsync()));
        Assert.False((await UserAsync(email))!.EmailConfirmed);

        Assert.Equal("/sebet", (await ConfirmAsync(client, link, Password)).Headers.Location?.ToString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hesab")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(CreateClient(app), link, Password)).StatusCode); // link bir dəfəlikdir
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(CreateClient(app), email, Password)).StatusCode);
    }

    [DatabaseFact]
    public async Task Form_does_not_show_whether_the_address_has_an_account()
    {
        var emails = new FakeEmailSender();
        using var app = Create(_database, emails);
        var (taken, free) = (NewEmail(), NewEmail());
        await RegisterAsync(CreateClient(app), taken);
        var before = await UserAsync(taken);
        Assert.Equal(await PageAsync(await SubmitRegistrationAsync(CreateClient(app), free), free), await PageAsync(await SubmitRegistrationAsync(CreateClient(app), taken), taken));

        var after = await UserAsync(taken);
        Assert.Equal((before!.PasswordHash, before.SecurityStamp, before.CreatedAt), (after!.PasswordHash, after.SecurityStamp, after.CreatedAt));
        for (var i = 0; i < 100 && emails.Sent.IsEmpty; i++) await Task.Delay(50);
        var message = Assert.Single(emails.Sent);
        Assert.Equal((taken, "Hesabınız artıq var"), (message.To, message.Subject));

        // Ünvana saatda ən çoxu 3 məktub; hədd cavabda bildirilmir
        for (var i = 0; i < 4; i++) Assert.Contains("E-poçtunuzu yoxlayın", await PageAsync(await SubmitRegistrationAsync(CreateClient(app), taken), taken));
        await Task.Delay(300);
        Assert.Equal(2, emails.Sent.Count); // biri ilk qeydiyyatın təsdiq məktubu idi
    }

    [DatabaseFact]
    public async Task Address_cannot_be_taken_in_advance_by_someone_else()
    {
        using var app = Create(_database);
        var email = NewEmail();
        await SubmitRegistrationAsync(CreateClient(app), email, password: "hucumcu-Parol-1");
        var old = await ConfirmationLinkAsync(email);

        // Əsl sahib qeydiyyatdan keçəndə əvvəlki şifrə və link işləmir
        await SubmitRegistrationAsync(CreateClient(app), email);
        var link = old;
        for (var i = 0; i < 100 && link == old; i++, await Task.Delay(50)) link = await ConfirmationLinkAsync(email);
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(CreateClient(app), old, "hucumcu-Parol-1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(CreateClient(app), link, "hucumcu-Parol-1")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await ConfirmAsync(CreateClient(app), link, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(CreateClient(app), email, "hucumcu-Parol-1")).StatusCode);
    }

    [DatabaseFact]
    public async Task Reset_link_also_confirms_the_address()
    {
        var emails = new FakeEmailSender();
        using var app = Create(_database, emails);
        var (client, email) = (CreateClient(app), NewEmail());
        await SubmitRegistrationAsync(client, email);
        await PostAsync(client, "/hesab/sifre-berpasi", new { Email = email });
        for (var i = 0; i < 100 && emails.Sent.IsEmpty; i++) await Task.Delay(50);
        var link = new Uri(WebUtility.HtmlDecode(Regex.Match(Assert.Single(emails.Sent).Html, "href=\"([^\"]+)\"").Groups[1].Value));
        var query = System.Web.HttpUtility.ParseQueryString(link.Query);
        await PostAsync(client, "/hesab/yeni-sifre", new { UserId = query["userId"], Token = query["token"], Password = "yeni-Parol-22", ConfirmPassword = "yeni-Parol-22" }, link.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(client, email, "yeni-Parol-22")).StatusCode);
    }

    [DatabaseFact]
    public async Task Only_old_unconfirmed_registrations_are_deleted()
    {
        await using var db = _database.CreateContext();
        ApplicationUser Add(bool confirmed, int days)
        {
            var email = NewEmail();
            var user = new ApplicationUser { UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, FullName = "Test", EmailConfirmed = confirmed, CreatedAt = DateTime.UtcNow.AddDays(-days) };
            db.Users.Add(user);
            return user;
        }
        var (abandoned, recent, customer) = (Add(false, 8), Add(false, 6), Add(true, 400));
        await db.SaveChangesAsync();
        await AccountService.DeleteUnconfirmedAsync(db, default);
        Assert.Null(await UserAsync(abandoned.Email!));
        Assert.NotNull(await UserAsync(recent.Email!));
        Assert.NotNull(await UserAsync(customer.Email!));
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    [DatabaseFact]
    public async Task Admin_session_is_short_and_customer_session_is_not()
    {
        var (clock, address) = (new TestClock(), NewEmail());
        using var app = Create(_database, null, ("Admin:Email", address), ("Admin:Password", "uzun-admin-parolu"))
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)));
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();
        async Task<HttpClient> AdminAsync()
        {
            var client = CreateClient(app);
            var cookie = (await LoginAsync(client, address, "uzun-admin-parolu")).Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("fs.auth="));
            Assert.DoesNotContain("expires", cookie); // brauzer bağlananda silinir
            return client;
        }
        static async Task<bool> IsOpenAsync(HttpClient client, string url) => (await client.GetAsync(url)).StatusCode == HttpStatusCode.OK;

        var customer = CreateClient(app);
        await RegisterAsync(customer, NewEmail());
        var (idle, busy) = (await AdminAsync(), await AdminAsync());
        for (var i = 0; i < 7; i++) // hər 100 dəqiqədən bir istifadə: 11 saat 40 dəqiqə
        {
            clock.UtcNow += TimeSpan.FromMinutes(100);
            Assert.True(await IsOpenAsync(busy, "/admin"));
        }
        Assert.False(await IsOpenAsync(idle, "/admin"));
        // Şifrə dəyişəndə cookie yenidən yazılır, amma 12 saatlıq hədd uzanmır
        var changed = await PostAsync(busy, "/hesab/sifre", new { CurrentPassword = "uzun-admin-parolu", Password = "yeni-admin-parolu", ConfirmPassword = "yeni-admin-parolu" });
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.True(await IsOpenAsync(busy, "/admin"));
        clock.UtcNow += TimeSpan.FromMinutes(30);
        Assert.False(await IsOpenAsync(busy, "/admin"));

        Assert.True(await IsOpenAsync(customer, "/hesab"));
        clock.UtcNow += TimeSpan.FromDays(13);
        Assert.True(await IsOpenAsync(customer, "/hesab"));
    }

    [DatabaseFact]
    public async Task Searches_are_limited_but_plain_pages_are_not()
    {
        using var app = Create(_database, null, ("RateLimit:SearchesPerMinute", "3"));
        var client = CreateClient(app);
        foreach (var url in new[] { "/magaza/axtar?q=don", "/magaza?q=don", "/magaza?minPrice=10" }) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        foreach (var url in new[] { "/magaza/axtar?q=don", "/magaza?Q=don", "/magaza?color=qara", "/magaza?size=M" }) Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(url)).StatusCode);
        Assert.Contains("Bir dəqiqə gözləyib", WebUtility.HtmlDecode(await (await client.GetAsync("/magaza?q=don")).Content.ReadAsStringAsync()));
        foreach (var url in new[] { "/magaza", "/magaza?page=2", "/magaza?sort=price-asc" }) Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }
}
