using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FashionStore.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Serilog-un loggeri proses üzrə birdir: paralel testlərin sətirləri başqasının faylına düşərdi, ona görə bu sinif tək icra olunur.</summary>
[CollectionDefinition(nameof(ErrorHandlingTests), DisableParallelization = true)]
public class ErrorHandlingCollection { }

/// <summary>Xəta səhifələri və loglar: istifadəçi həmişə səhifə görür, nasazlıq logda bir dəfə və şəxsi məlumatsız qalır.</summary>
[Collection(nameof(ErrorHandlingTests))]
public class ErrorHandlingTests : IClassFixture<BaseDatabaseFixture>, IDisposable
{
    private readonly BaseDatabaseFixture _database;
    private readonly string _logs = Path.Combine(Path.GetTempPath(), "fashionstore-tests", Guid.NewGuid().ToString("N"));

    public ErrorHandlingTests(BaseDatabaseFixture database) => _database = database;

    public void Dispose()
    {
        if (Directory.Exists(_logs)) Directory.Delete(_logs, true);
    }

    private WebApplicationFactory<Program> Start(params (string, string)[] settings) => Create(_database, null, settings
        .Append(("Serilog:WriteTo:1:Args:path", Path.Combine(_logs, "app-.log"))).Append(("Serilog:WriteTo:2:Args:path", Path.Combine(_logs, "error-.log"))).ToArray());

    /// <summary>Sayt faylı açıq saxlayır, ona görə paylaşılan rejimdə oxunur.</summary>
    private string Log(string name)
    {
        var text = new StringBuilder();
        foreach (var path in Directory.GetFiles(_logs, name + "-*.log"))
        {
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            text.Append(reader.ReadToEnd());
        }
        return text.ToString();
    }

    private static int Entries(string log) => Regex.Matches(log, @"^\d{4}-\d\d-\d\d ", RegexOptions.Multiline).Count;

    [DatabaseFact]
    public async Task Signed_in_user_sees_the_error_page_when_the_database_is_down()
    {
        var isDown = false;
        using var app = Start().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddScoped(_ => isDown ? throw new InvalidOperationException("Baza sönüb") : _database.CreateContext());
            services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        }));
        var client = CreateClient(app);
        await RegisterAsync(client, NewEmail());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hesab")).StatusCode);

        isDown = true;
        var response = await client.GetAsync("/magaza");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Nəsə düz getmədi", html);
        Assert.DoesNotContain("Baza sönüb", html);
        // Müştərinin dediyi kodla xəta logda tapılır
        var code = Regex.Match(html, "Sorğu kodu: ([^<]+)<").Groups[1].Value;
        Assert.Matches($@"\[ERR\] {Regex.Escape(code)} An unhandled exception", Log("error"));
        Assert.Contains($"[ERR] {code} HTTP \"GET\" \"/magaza\" responded 500", Log("app"));
        Assert.DoesNotContain("/xeta/", Log("app"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/elaqe")).StatusCode);

        isDown = false;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hesab")).StatusCode); // sessiya itməyib
    }

    [DatabaseFact]
    public async Task Bad_requests_are_not_server_errors()
    {
        using var app = Start();
        var client = CreateClient(app);
        var broken = new StringContent("--b\r\nxxx");
        broken.Headers.ContentType = new("multipart/form-data") { Parameters = { new("boundary", "b") } };
        var tooManyFields = new FormUrlEncodedContent(Enumerable.Range(0, 2000).Select(i => new KeyValuePair<string, string>("a" + i, "1")));
        foreach (var response in new[] { await client.PostAsync("/elaqe", broken), await client.PostAsync("/elaqe", tooManyFields) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("Sorğu qəbul olunmadı", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }
        // Xəta ünvanını əl ilə açmaq saxta xəta yaratmır
        foreach (var url in new[] { "/xeta/500", "/xeta/200", "/xeta/9999", "/xeta" }) Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/xeta/403")).StatusCode);
        Assert.Equal(0, Entries(Log("error")));
    }

    [DatabaseFact]
    public async Task Logs_have_no_personal_data_and_cannot_be_forged()
    {
        using var app = Start(("Smtp:Password", "smtp-gizli-parol"));
        var (client, email) = (CreateClient(app), NewEmail());
        await RegisterAsync(client, email);
        await SubmitRegistrationAsync(CreateClient(app), email); // təkrar ünvan
        for (var i = 0; i < 6; i++) await LoginAsync(CreateClient(app), email, "yanlis-parol-1");
        await PostAsync(CreateClient(app), "/hesab/sifre-berpasi", new { Email = email });
        await PostAsync(client, "/elaqe", new { Name = "Gizliadam", Email = email, Message = "Gizli mesajın mətni" });
        await client.GetAsync("/hesab/yeni-sifre?userId=1&token=gizli-token");
        await client.GetAsync("/yoxdur%0A2026-01-01 00:00:00.000 +04:00 [ERR] saxta");

        var log = Log("app");
        foreach (var secret in new[] { email, Password, "yanlis-parol-1", "Aysel", "501234567", "50 123 45 67", "Gizli", "gizli" }) Assert.DoesNotContain(secret, log);
        Assert.DoesNotMatch(@"(?m)^2026-01-01.*saxta", log);
        Assert.Contains("Uğursuz giriş", log);
        Assert.Contains("Bağlı hesaba giriş cəhdi", log);
        Assert.Contains("\"Cloudinary\" təyin edilməyib", log);
    }

    [Fact]
    public void Search_text_has_no_zero_byte() => Assert.Equal("%ab%", FashionStore.Extensions.SearchPattern.CreateRaw("a\0b"));

    [Fact]
    public async Task Only_requests_abandoned_by_the_visitor_are_silenced()
    {
        static async Task<int> RunAsync(bool aborted, Exception exception)
        {
            var context = new DefaultHttpContext { RequestAborted = new CancellationToken(aborted) };
            await new RequestGuardMiddleware(_ => throw exception).InvokeAsync(context);
            return context.Response.StatusCode;
        }
        Assert.Equal(499, await RunAsync(true, new TaskCanceledException()));
        await Assert.ThrowsAsync<TaskCanceledException>(() => RunAsync(false, new TaskCanceledException()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(true, new InvalidOperationException()));
    }
}
