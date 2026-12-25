using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FashionStore.Tests;

/// <summary>Səhifələr baza olmadan da açılır, çünki bu mərhələdə məhsullar hələ brauzerdəki demo fayldan gəlir.</summary>
public class PageTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PageTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Theory]
    [InlineData("/", "Az geyim,<br>çox kombin")]
    [InlineData("/magaza?gender=women&category=jeans", "productGrid")]
    [InlineData("/mehsul/qolsuz-ketan-don", "data-slug=\"qolsuz-ketan-don\"")]
    [InlineData("/sebet", "cartView")]
    [InlineData("/sifaris", "checkoutForm")]
    [InlineData("/sifaris/tamamlandi", "orderView")]
    [InlineData("/istek-siyahisi", "wishlistGrid")]
    [InlineData("/hesab/giris", "registerForm")]
    [InlineData("/haqqimizda", "Haqqımızda")]
    [InlineData("/elaqe", "contactForm")]
    public async Task Page_renders_its_own_content(string url, string expected)
    {
        var response = await _factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Every_internal_link_and_asset_works()
    {
        var client = _factory.CreateClient();
        var urls = new HashSet<string>();
        foreach (var page in new[] { "/", "/magaza", "/mehsul/x", "/sebet", "/sifaris", "/sifaris/tamamlandi", "/istek-siyahisi", "/hesab/giris", "/haqqimizda", "/elaqe" })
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
            Assert.True(response.IsSuccessStatusCode, $"{url} -> {(int)response.StatusCode}");
        }
    }

    [Theory]
    [InlineData("/yoxdur")]
    [InlineData("/mehsul/<script>")]
    public async Task Unknown_url_returns_custom_404(string url)
    {
        var response = await _factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Səhifə tapılmadı", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Production_error_page_has_headers_and_hides_details()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("environment", "Production"));
        var response = await factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") }).GetAsync("/xeta/500");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Nəsə düz getmədi", html);
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }
}
