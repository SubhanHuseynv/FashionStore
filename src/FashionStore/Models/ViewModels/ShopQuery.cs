using System.Globalization;
using FashionStore.Models.Enums;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Models.ViewModels;

/// <summary>
/// Mağazanın vəziyyəti tam olaraq URL-dədir: /magaza?gender=women&amp;category=donlar&amp;size=M&amp;page=2.
/// Tanınmayan dəyərləri CatalogService atır, ona görə səhv link xəta vermir.
/// </summary>
public record ShopQuery
{
    public const string Newest = "newest";
    public const string PriceAscending = "price-asc";
    public const string PriceDescending = "price-desc";

    [FromQuery(Name = "gender")] public Gender? Gender { get; init; }
    [FromQuery(Name = "category")] public string[] Categories { get; init; } = Array.Empty<string>();
    [FromQuery(Name = "size")] public string[] Sizes { get; init; } = Array.Empty<string>();
    [FromQuery(Name = "color")] public string[] Colors { get; init; } = Array.Empty<string>();
    [FromQuery(Name = "minPrice")] public decimal? MinPrice { get; init; }
    [FromQuery(Name = "maxPrice")] public decimal? MaxPrice { get; init; }
    [FromQuery(Name = "new")] public bool OnlyNew { get; init; }
    [FromQuery(Name = "sale")] public bool OnlySale { get; init; }
    [FromQuery(Name = "q")] public string? Q { get; init; }
    [FromQuery(Name = "sort")] public string Sort { get; init; } = Newest;
    [FromQuery(Name = "page")] public int Page { get; init; } = 1;

    /// <summary>Bölmə və sıralama qalır, bütün filterlər silinir.</summary>
    public ShopQuery Reset() => new() { Gender = Gender, Sort = Sort };

    public string ToUrl(string path)
    {
        var query = new QueryBuilder();
        if (Gender is { } gender) query.Add("gender", gender.ToString().ToLowerInvariant());
        query.Add("category", Categories);
        query.Add("size", Sizes);
        query.Add("color", Colors);
        if (MinPrice is { } min) query.Add("minPrice", min.ToString("0.##", CultureInfo.InvariantCulture));
        if (MaxPrice is { } max) query.Add("maxPrice", max.ToString("0.##", CultureInfo.InvariantCulture));
        if (OnlyNew) query.Add("new", "true");
        if (OnlySale) query.Add("sale", "true");
        if (!string.IsNullOrEmpty(Q)) query.Add("q", Q);
        if (Sort != Newest) query.Add("sort", Sort);
        if (Page > 1) query.Add("page", Page.ToString(CultureInfo.InvariantCulture));
        return path + query;
    }
}
