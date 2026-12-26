using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FashionStore.Extensions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Axtarış sistemlərinin gördüyü: canonical, noindex, sitemap, robots, struktur məlumat; keş və sıxılma.</summary>
public class SeoTests : IClassFixture<DemoDatabaseFixture>, IDisposable
{
    private readonly DemoDatabaseFixture _database;
    private readonly WebApplicationFactory<Program> _app;

    public SeoTests(DemoDatabaseFixture database)
    {
        _database = database;
        _app = Create(database);
    }

    public void Dispose() => _app.Dispose();

    private static string? Canonical(string html) => Regex.Match(html, "rel=\"canonical\" href=\"([^\"]+)\"") is { Success: true } match ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;

    [DatabaseTheory]
    [InlineData("/", "/")]
    [InlineData("/?utm_source=x", "/")]
    [InlineData("/magaza?sort=price-asc&gender=women", "/magaza?gender=women")]
    [InlineData("/magaza?gender=women&category=yoxdur", "/magaza?gender=women")]
    [InlineData("/magaza?page=2", "/magaza?page=2")]
    [InlineData("/magaza?page=999", "/magaza?page=4")]
    [InlineData("/magaza?sale=true", "/magaza?sale=true")]
    [InlineData("/mehsul/qolsuz-ketan-don?reviewPage=3", "/mehsul/qolsuz-ketan-don")]
    [InlineData("/magaza?color=qara", null)]
    [InlineData("/magaza?q=palto", null)]
    [InlineData("/magaza?minPrice=50", null)]
    [InlineData("/sebet", null)]
    [InlineData("/hesab/giris", null)]
    [InlineData("/istek-siyahisi", null)]
    [InlineData("/yoxdur", null)]
    public async Task Only_distinct_public_pages_are_indexed(string url, string? canonical)
    {
        var html = await (await CreateClient(_app).GetAsync(url)).Content.ReadAsStringAsync();
        Assert.Equal(canonical == null ? null : "https://magaza.test" + canonical, Canonical(html));
        Assert.Equal(canonical == null, html.Contains("name=\"robots\" content=\"noindex"));
        Assert.Equal(canonical == null ? 0 : 1, Regex.Matches(html, "property=\"og:url\"").Count);
    }

    [DatabaseFact]
    public async Task Sitemap_lists_only_pages_that_open_and_are_canonical()
    {
        string hidden;
        await using (var db = _database.CreateContext())
        {
            var product = await db.Products.OrderBy(p => p.Id).LastAsync();
            product.IsActive = false;
            hidden = product.Slug;
            await db.SaveChangesAsync();
        }
        try
        {
            var client = CreateClient(_app);
            var response = await client.GetAsync("/sitemap.xml");
            Assert.Equal("application/xml", response.Content.Headers.ContentType!.MediaType);
            var urls = XDocument.Parse(await response.Content.ReadAsStringAsync()).Descendants().Where(e => e.Name.LocalName == "loc").Select(e => e.Value).ToList();
            Assert.Equal(39, urls.Count(u => u.Contains("/mehsul/")));
            Assert.DoesNotContain(urls, u => u.EndsWith("/" + hidden));
            Assert.Equal(urls.Count, urls.Distinct().Count());
            foreach (var url in urls.Where(u => !u.Contains("/mehsul/")).Append(urls.First(u => u.Contains("/mehsul/"))))
                Assert.Equal(url, Canonical(await client.GetStringAsync(new Uri(url).PathAndQuery)));

            var robots = await client.GetStringAsync("/robots.txt");
            Assert.Contains("Disallow: /admin\n", robots);
            Assert.Contains("Sitemap: https://magaza.test/sitemap.xml", robots);
        }
        finally
        {
            await using var db = _database.CreateContext();
            (await db.Products.SingleAsync(p => p.Slug == hidden)).IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [DatabaseFact]
    public async Task Product_page_describes_the_product_and_cannot_be_broken_by_its_text()
    {
        await using var db = _database.CreateContext();
        var product = await db.Products.SingleAsync(p => p.Slug == "qolsuz-ketan-don");
        var name = product.Name;
        product.Name = "Don </script><script>alert(1)</script>";
        await db.SaveChangesAsync();
        try
        {
            var html = await CreateClient(_app).GetStringAsync("/mehsul/qolsuz-ketan-don");
            Assert.DoesNotContain("<script>alert", html);
            var data = Regex.Matches(html, "<script type=\"application/ld\\+json\">(.*?)</script>").Select(m => JsonDocument.Parse(m.Groups[1].Value).RootElement).ToDictionary(d => d.GetProperty("@type").GetString()!);
            Assert.Equal(product.Name, data["Product"].GetProperty("name").GetString());
            var offer = data["Product"].GetProperty("offers");
            Assert.Equal("AZN", offer.GetProperty("priceCurrency").GetString());
            Assert.Matches(@"^\d+\.\d\d$", offer.GetProperty("price").GetString());
            Assert.Equal("https://schema.org/InStock", offer.GetProperty("availability").GetString());
            Assert.False(data["Product"].TryGetProperty("aggregateRating", out _)); // rəy yoxdur
            Assert.Equal(4, data["BreadcrumbList"].GetProperty("itemListElement").GetArrayLength());
            Assert.Contains("property=\"og:image\" content=\"https://", html);
        }
        finally
        {
            product.Name = name;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public void Description_is_cut_between_words()
    {
        Assert.Equal("Qısa mətn", Seo.Shorten("Qısa\r\n mətn"));
        var text = Seo.Shorten(string.Join(' ', Enumerable.Repeat("kətan", 60)));
        Assert.True(text.Length <= Seo.DescriptionLength);
        Assert.EndsWith("kətan…", text);
    }

    [DatabaseFact]
    public async Task Pages_are_compressed_static_files_are_cached_and_head_works()
    {
        var client = CreateClient(_app);
        async Task<HttpResponseMessage> SendAsync(string url, string method = "GET")
        {
            var request = new HttpRequestMessage(new HttpMethod(method), url);
            request.Headers.Add("Accept-Encoding", "br");
            return await client.SendAsync(request);
        }
        Assert.Contains("br", (await SendAsync("/magaza")).Content.Headers.ContentEncoding);
        Assert.Empty((await SendAsync("/hesab/giris")).Content.Headers.ContentEncoding); // şəxsi səhifə

        var css = Regex.Match(await client.GetStringAsync("/"), "/css/base\\.css\\?v=[^\"]+").Value;
        Assert.Equal(TimeSpan.FromDays(365), (await SendAsync(css)).Headers.CacheControl!.MaxAge);
        Assert.Equal(TimeSpan.FromDays(1), (await SendAsync("/css/base.css")).Headers.CacheControl!.MaxAge);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync("/magaza", "HEAD")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync("/yoxdur", "HEAD")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SendAsync("/admin", "HEAD")).StatusCode);
    }
}
