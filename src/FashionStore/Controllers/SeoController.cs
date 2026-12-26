using System.Text;
using System.Xml;
using FashionStore.Extensions;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Controllers;

public class SeoController : Controller
{
    /// <summary>Development-dəki sayt internetə açılsa belə, indekslənmir.</summary>
    [HttpGet("/robots.txt")]
    public IActionResult Robots([FromServices] IWebHostEnvironment environment) => Content(environment.IsDevelopment()
        ? "User-agent: *\nDisallow: /\n"
        : "User-agent: *\nDisallow: /admin\nDisallow: /hesab\nDisallow: /sebet\nDisallow: /sifaris\nDisallow: /istek-siyahisi\nDisallow: /magaza/axtar\n\n" +
          $"Sitemap: {HttpContext.SiteUrl()}/sitemap.xml\n", "text/plain", Encoding.UTF8);

    [HttpGet("/sitemap.xml")]
    [ResponseCache(Duration = 3600)]
    public async Task<IActionResult> Sitemap([FromServices] CatalogService catalog, CancellationToken cancellationToken)
    {
        var (navigation, products) = (await catalog.GetNavigationAsync(cancellationToken), await catalog.GetSitemapAsync(cancellationToken));
        var pages = new List<string> { "/", "/magaza" };
        foreach (var (gender, categories) in new[] { (Gender.Women, navigation.Women), (Gender.Men, navigation.Men) })
        {
            if (categories.Count == 0) continue;
            pages.Add(new ShopQuery { Gender = gender }.ToUrl("/magaza"));
            pages.AddRange(categories.Select(c => new ShopQuery { Gender = gender, Categories = new[] { c.Slug } }.ToUrl("/magaza")));
        }
        pages.AddRange(new[] { "/haqqimizda", "/elaqe" });

        var site = HttpContext.SiteUrl();
        await using var stream = new MemoryStream();
        await using (var xml = XmlWriter.Create(stream, new XmlWriterSettings { Async = true, Encoding = new UTF8Encoding(false) }))
        {
            const string ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
            async Task AddAsync(string path, DateTime? modified)
            {
                await xml.WriteStartElementAsync(null, "url", ns);
                await xml.WriteElementStringAsync(null, "loc", ns, site + path);
                if (modified is { } at) await xml.WriteElementStringAsync(null, "lastmod", ns, at.ToString("yyyy-MM-dd"));
                await xml.WriteEndElementAsync();
            }
            await xml.WriteStartDocumentAsync();
            await xml.WriteStartElementAsync(null, "urlset", ns);
            foreach (var path in pages) await AddAsync(path, null);
            foreach (var product in products) await AddAsync("/mehsul/" + product.Slug, product.UpdatedAt);
            await xml.WriteEndElementAsync();
        }
        return File(stream.ToArray(), "application/xml");
    }
}
