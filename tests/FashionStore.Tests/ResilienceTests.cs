using System.Net;
using System.Net.Sockets;
using System.Text;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Filters;
using FashionStore.Models.Entities;
using FashionStore.Services.Email;
using FashionStore.Services.Images;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Məktub növbəsi, sönmüş baza, proxy, limitlər və böyük fayl.</summary>
public class ResilienceTests : IClassFixture<BaseDatabaseFixture>
{
    private readonly BaseDatabaseFixture _database;

    public ResilienceTests(BaseDatabaseFixture database) => _database = database;

    private sealed class BrokenSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) => throw new SocketException();
    }

    private async Task<List<OutgoingEmail>> QueueAsync()
    {
        await using var db = _database.CreateContext();
        return await db.OutgoingEmails.AsNoTracking().ToListAsync();
    }

    private static async Task WaitAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await condition()) return;
            await Task.Delay(50);
        }
        Assert.Fail("Gözlənilən vəziyyət 5 saniyəyə yaranmadı.");
    }

    [DatabaseFact]
    public async Task Unsent_email_survives_a_restart_and_is_stored_encrypted()
    {
        var email = NewEmail();
        using (var app = Create(_database)) await RegisterAsync(CreateClient(app), email);
        using (var app = Create(_database).WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IEmailSender, BrokenSender>())))
        {
            await PostAsync(CreateClient(app), "/hesab/sifre-berpasi", new { Email = email });
            await WaitAsync(async () => (await QueueAsync()).Any(e => e.Attempts == 1 && e.NextAttemptAt < DateTime.UtcNow.AddMinutes(1)));
        }
        var stored = Assert.Single(await QueueAsync());
        Assert.DoesNotContain(email, Encoding.UTF8.GetString(stored.Content));
        Assert.DoesNotContain("token=", Encoding.UTF8.GetString(stored.Content));
        await using (var db = _database.CreateContext()) await db.Database.ExecuteSqlRawAsync(@"UPDATE ""OutgoingEmails"" SET ""NextAttemptAt"" = now()");

        var emails = new FakeEmailSender();
        using var restarted = Create(_database, emails);
        _ = restarted.Server; // sorğu gəlmədən də göndərilir
        await WaitAsync(async () => (await QueueAsync()).Count == 0);
        Assert.Equal(email, Assert.Single(emails.Sent).To);

        // Hesab olmayanda boş qeyd yazılır və göndərilmədən silinir
        await PostAsync(CreateClient(restarted), "/hesab/sifre-berpasi", new { Email = NewEmail() });
        await WaitAsync(async () => (await QueueAsync()).Count == 0);
        Assert.Single(emails.Sent);
    }

    [DatabaseFact]
    public async Task Two_servers_send_each_email_once()
    {
        var (first, second) = (new FakeEmailSender(), new FakeEmailSender());
        using var a = Create(_database, first);
        using var b = Create(_database, second);
        var queues = new[] { a, b }.Select(app => app.Services.GetRequiredService<EmailQueue>()).ToList();
        await using (var db = _database.CreateContext())
        {
            for (var i = 0; i < 40; i++) queues[0].Add(db, new EmailMessage($"{i}@mail.az", "Mövzu", "Mətn"));
            await db.SaveChangesAsync();
        }
        queues.ForEach(q => q.Wake());
        await WaitAsync(async () => (await QueueAsync()).Count == 0);
        Assert.Equal(40, first.Sent.Count + second.Sent.Count);
        Assert.Equal(40, first.Sent.Concat(second.Sent).Select(m => m.To).Distinct().Count());
    }

    [Fact]
    public void Unreachable_database_is_not_retried_by_every_query()
    {
        var circuit = new DatabaseCircuit();
        circuit.Record(new NpgsqlException("The connection pool has been exhausted", new TimeoutException()));
        circuit.Record(new NpgsqlException("Ləğv", new OperationCanceledException()));
        circuit.ThrowIfOpen();
        circuit.Record(new NpgsqlException("Failed to connect", new SocketException()));
        Assert.Throws<NpgsqlException>(circuit.ThrowIfOpen);
    }

    [Theory]
    [InlineData("127.0.0.1", "", "9.9.9.9, 5.5.5.5", "5.5.5.5", "https")] // eyni serverdəki nginx: müştərinin özünün yazdığı 9.9.9.9 nəzərə alınmır
    [InlineData("10.0.0.7", "10.0.0.0/8, 7.7.7.7", "5.5.5.5, 7.7.7.7", "5.5.5.5", "https")] // CDN və nginx
    [InlineData("10.1.2.3", "10.0.0.7/8", "5.5.5.5", "5.5.5.5", "https")] // şəbəkə içindəki bir ünvanla yazılıb
    [InlineData("10.0.0.7", "", "5.5.5.5", "10.0.0.7", "http")] // siyahıda olmayana inanılmır
    public async Task Client_address_is_taken_only_from_a_trusted_proxy(string remote, string trusted, string forwarded, string expected, string scheme)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Proxy:Trusted"] = trusted }).Build();
        var options = new ServiceCollection().AddStoreProxy(configuration).BuildServiceProvider().GetRequiredService<IOptions<ForwardedHeadersOptions>>();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = forwarded;
        context.Request.Headers["X-Forwarded-Proto"] = string.Join(", ", forwarded.Split(", ").Select(_ => "https"));
        await new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, options).Invoke(context);
        Assert.Equal((expected, scheme), (context.Connection.RemoteIpAddress!.ToString(), context.Request.Scheme));
    }

    [Theory]
    [InlineData("10.0.0.300")]
    [InlineData("0.0.0.0/0")] // hamıya inanmaq olmaz
    [InlineData("10.0.0.0/8/1")]
    public void Wrong_proxy_setting_stops_the_site(string trusted) => Assert.Throws<InvalidOperationException>(() =>
        new ServiceCollection().AddStoreProxy(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Proxy:Trusted"] = trusted }).Build()));

    [Fact]
    public void Limit_counts_an_ipv6_network_as_one_visitor()
    {
        Assert.Equal(AttemptLimiter.Key(IPAddress.Parse("2001:db8:1:2::1")), AttemptLimiter.Key(IPAddress.Parse("2001:db8:1:2:ffff::9")));
        Assert.NotEqual(AttemptLimiter.Key(IPAddress.Parse("2001:db8:1:2::1")), AttemptLimiter.Key(IPAddress.Parse("2001:db8:1:3::1")));
        Assert.Equal("5.5.5.5", AttemptLimiter.Key(IPAddress.Parse("::ffff:5.5.5.5")));
    }

    [DatabaseFact]
    public async Task Cart_and_wishlist_share_a_limit_separate_from_forms()
    {
        using var app = Create(_database, null, ("RateLimit:CartChangesPerMinute", "2"));
        var client = CreateClient(app);
        Assert.Equal(HttpStatusCode.OK, (await FetchPostAsync(client, "/sebet/elave", ("variantId", 1), ("quantity", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await FetchPostAsync(client, "/istek-siyahisi", ("productId", 1), ("added", false))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await FetchPostAsync(client, "/sebet/say", ("variantId", 1), ("quantity", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/sebet")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await RegisterAsync(client, NewEmail())).StatusCode);
    }

    [DatabaseFact]
    public async Task Too_large_upload_gets_a_page_and_only_admins_are_read_to_the_end()
    {
        using var app = Create(_database);
        var client = CreateClient(app);
        var email = NewEmail();
        await RegisterAsync(client, email);
        Task<HttpResponseMessage> UploadAsync() => client.PostAsync("/admin/mehsullar/1/sekiller", new ByteArrayContent(new byte[ImageUploader.MaxRequestBytes + 1]));
        Assert.Equal("/xeta/403", (await UploadAsync()).Headers.Location?.AbsolutePath);

        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await users.AddToRoleAsync((await users.FindByEmailAsync(email))!, Roles.Admin);
        }
        client = CreateClient(app);
        await LoginAsync(client, email, Password);
        var response = await UploadAsync();
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Contains("Fayl çox böyükdür", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }
}
