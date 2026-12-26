using System.Globalization;
using System.Text.Json;
using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;
using Microsoft.AspNetCore.Html;

namespace FashionStore.Extensions;

/// <summary>
/// Axtarış sistemləri üçün ünvanlar və struktur məlumat (schema.org).
/// Səhifə ViewData["Canonical"] verirsə indekslənir, verməyən hər səhifə (səbət, hesab, filter nəticəsi, xəta) noindex olur.
/// </summary>
public static class Seo
{
    public const int DescriptionLength = 160;

    /// <summary>Saytın tam ünvanı: Site:BaseUrl, o yoxdursa (Development) sorğunun ünvanı.</summary>
    public static string SiteUrl(this HttpContext http)
    {
        var configured = http.RequestServices.GetRequiredService<IConfiguration>()["Site:BaseUrl"];
        return string.IsNullOrWhiteSpace(configured) ? $"{http.Request.Scheme}://{http.Request.Host}" : configured.TrimEnd('/');
    }

    public static string Absolute(string siteUrl, string pathOrUrl) => pathOrUrl.StartsWith('/') ? siteUrl + pathOrUrl : pathOrUrl;

    /// <summary>Söz ortadan kəsilmir, sətir sonları boşluq olur.</summary>
    public static string Shorten(string text)
    {
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length <= DescriptionLength) return text;
        var end = text.LastIndexOf(' ', DescriptionLength - 1);
        return text[..(end > 0 ? end : DescriptionLength - 1)].TrimEnd('.', ',', ' ') + "…";
    }

    public static IHtmlContent Product(string site, ProductPageViewModel page, string currency)
    {
        var (product, reviews) = (page.Product, page.Reviews);
        var data = new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org", ["@type"] = "Product", ["name"] = product.Name, ["description"] = Shorten(product.Description),
            ["category"] = product.CategoryName,
            ["image"] = product.Images.Select(i => Absolute(site, ImageUrls.Sized(i.Url, 1100))).ToArray(),
            ["offers"] = new Dictionary<string, object>
            {
                ["@type"] = "Offer", ["url"] = $"{site}/mehsul/{product.Slug}", ["price"] = product.Price.ToString("0.00", CultureInfo.InvariantCulture), ["priceCurrency"] = currency,
                ["itemCondition"] = "https://schema.org/NewCondition",
                ["availability"] = "https://schema.org/" + (product.Variants.Any(v => v.Stock > 0) ? "InStock" : "OutOfStock")
            }
        };
        // Google rəyi olmayan məhsulda boş reytinqi xəta sayır
        if (reviews.Reviews.Total > 0)
            data["aggregateRating"] = new Dictionary<string, object> { ["@type"] = "AggregateRating", ["ratingValue"] = Math.Round(reviews.Average, 1), ["reviewCount"] = reviews.Reviews.Total };
        return Script(data);
    }

    public static IHtmlContent Breadcrumbs(string site, params (string Name, string Path)[] items) => Script(new Dictionary<string, object>
    {
        ["@context"] = "https://schema.org", ["@type"] = "BreadcrumbList",
        ["itemListElement"] = items.Select((item, i) => new Dictionary<string, object> { ["@type"] = "ListItem", ["position"] = i + 1, ["name"] = item.Name, ["item"] = site + item.Path }).ToArray()
    });

    public static IHtmlContent Store(string site, StoreSettings settings)
    {
        var data = new Dictionary<string, object> { ["@context"] = "https://schema.org", ["@type"] = "OnlineStore", ["name"] = settings.StoreName, ["url"] = site + "/" };
        if (settings.LogoUrl != null) data["logo"] = Absolute(site, ImageUrls.Sized(settings.LogoUrl, 400));
        if (settings.InstagramUrl != null) data["sameAs"] = new[] { settings.InstagramUrl };
        if (settings.PhoneNumber != null) data["telephone"] = settings.PhoneNumber;
        if (settings.ContactEmail != null) data["email"] = settings.ContactEmail;
        return Script(data);
    }

    /// <summary>JsonSerializer-in standart kodlaşdırması &lt;, &gt; və &amp; simvollarını \u003C kimi yazır: məhsulun adı &lt;/script&gt; ilə skriptdən çıxa bilmir.</summary>
    private static IHtmlContent Script(object data) => new HtmlString($"<script type=\"application/ld+json\">{JsonSerializer.Serialize(data)}</script>");
}
