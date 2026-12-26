using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FashionStore.Tests;

/// <summary>Demo kataloqu olan bazada bütün səhifələr, linklər və xəta səhifələri.</summary>
public class PageTests : IClassFixture<DemoDatabaseFixture>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;

    public PageTests(DemoDatabaseFixture database) => _factory = TestApp.Create(database);

    public void Dispose() => _factory.Dispose();

    /// <summary>Baza bağlantısı olmayan sayt. "Testing" və "Production" mühitlərində User Secrets oxunmur.</summary>
    private static WebApplicationFactory<Program> WithoutDatabase(string environment) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("environment", environment).UseSetting("ConnectionStrings:DefaultConnection", "")
            .UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(Path.GetTempPath(), "fashionstore-tests", "app-.log"))
            .UseSetting("Serilog:WriteTo:2:Args:path", Path.Combine(Path.GetTempPath(), "fashionstore-tests", "error-.log")));

    [DatabaseTheory]
    [InlineData("/", "Az geyim,&#xA;çox kombin")]
    [InlineData("/magaza?gender=women&category=cinsler", "productGrid")]
    [InlineData("/mehsul/qolsuz-ketan-don", "Qolsuz kətan don</h1>")]
    [InlineData("/sebet", "Səbətiniz boşdur")]
    [InlineData("/sifaris", "Səbətiniz boşdur")]
    [InlineData("/istek-siyahisi", "wishlistGrid")]
    [InlineData("/hesab/giris", "registerForm")]
    [InlineData("/haqqimizda", "Haqqımızda")]
    [InlineData("/elaqe", "contactForm")]
    public async Task Page_renders_its_own_content(string url, string expected)
    {
        var response = await TestApp.CreateClient(_factory).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync());
    }

    [DatabaseFact]
    public async Task Every_internal_link_and_asset_works()
    {
        var client = TestApp.CreateClient(_factory);
        var urls = new HashSet<string>();
        foreach (var page in new[] { "/", "/magaza", "/mehsul/qolsuz-ketan-don", "/sebet", "/sifaris", "/istek-siyahisi", "/hesab/giris", "/haqqimizda", "/elaqe" })
        {
            var html = await client.GetStringAsync(page);
            Assert.DoesNotContain("asp-", html);
            Assert.DoesNotContain("href=\"\"", html);
            foreach (Match match in Regex.Matches(html, "(?:href|src|action)=\"(/[^\"]*)\"")) urls.Add(WebUtility.HtmlDecode(match.Groups[1].Value));
        }

        Assert.True(urls.Count > 30);
        foreach (var url in urls)
        {
            var response = await client.GetAsync(url);
            Assert.True((int)response.StatusCode < 400, $"{url} -> {(int)response.StatusCode}");
        }
    }

    [DatabaseTheory]
    [InlineData("/yoxdur")]
    [InlineData("/mehsul/bele-mehsul-yoxdur")]
    [InlineData("/mehsul/<script>")]
    public async Task Unknown_url_returns_custom_404(string url)
    {
        var response = await TestApp.CreateClient(_factory).GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Səhifə tapılmadı", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Production_error_page_has_headers_and_hides_details()
    {
        using var factory = WithoutDatabase("Production");
        var response = await factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }).GetAsync("/magaza");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Nəsə düz getmədi", html);
        Assert.DoesNotContain("InvalidOperationException", html);
        Assert.DoesNotContain("DefaultConnection", html);
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Static_page_opens_without_database()
    {
        using var factory = WithoutDatabase("Testing");
        var response = await TestApp.CreateClient(factory).GetAsync("/elaqe");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("contactForm", await response.Content.ReadAsStringAsync());
    }
}
