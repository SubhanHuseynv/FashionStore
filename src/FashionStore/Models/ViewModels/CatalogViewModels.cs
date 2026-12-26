using FashionStore.Extensions;
using FashionStore.Models.Enums;

namespace FashionStore.Models.ViewModels;

public record ColorSwatch(string Name, string HexCode);

public record ProductCard(int Id, string Name, string Slug, decimal Price, decimal? OldPrice, bool IsNew, bool InStock,
    IReadOnlyList<string> Images, IReadOnlyList<ColorSwatch> Colors);

public record CategoryLink(string Slug, string Name);

/// <summary>Menyu: hər bölmədə satışda məhsulu olan əsas kateqoriyalar.</summary>
public record Navigation(IReadOnlyList<CategoryLink> Women, IReadOnlyList<CategoryLink> Men)
{
    public static readonly Navigation Empty = new(Array.Empty<CategoryLink>(), Array.Empty<CategoryLink>());
}

public record HomeViewModel(Navigation Navigation, IReadOnlyList<ProductCard> Women, IReadOnlyList<ProductCard> Men,
    IReadOnlyList<ProductCard> New, IReadOnlyList<ProductCard> BestSellers, bool HasSales, bool HasDiscounts)
{
    public HomeBanners Banners { get; init; } = null!;
}

public record SitemapProduct(string Slug, DateTime UpdatedAt);

public record CategoryOption(string Slug, string Name, bool IsChild);
public record ColorOption(string Slug, string Name, string HexCode);

public record ShopViewModel(ShopQuery Query, PagedList<ProductCard> Products,
    IReadOnlyList<CategoryOption> Categories, IReadOnlyList<string> Sizes, IReadOnlyList<ColorOption> Colors)
{
    public string Currency { get; init; } = "AZN";

    public string Heading
    {
        get
        {
            if (Query.Q != null) return $"“{Query.Q}” üzrə nəticələr";
            var gender = Query.Gender?.Name();
            string Join(string text, string alone) => gender == null ? alone : $"{gender}: {text}";
            if (Query.Categories.Length == 1)
            {
                var name = Categories.First(c => c.Slug == Query.Categories[0]).Name;
                return Join(name, name);
            }
            if (Query.OnlySale) return Join("endirim", "Endirim");
            if (Query.OnlyNew) return Join("yenilər", "Yenilər");
            return gender == null ? "Bütün məhsullar" : $"{gender} kolleksiyası";
        }
    }

    /// <summary>
    /// İndekslənən səhifələr: bölmə, bir kateqoriya, endirim, yenilər və onların səhifələri. Sıralama eyni məhsulları göstərir, ona görə ünvandan çıxır.
    /// Axtarış və digər filterlərin birləşmələri minlərlə oxşar səhifə yaradardı: onlar üçün null.
    /// </summary>
    public string? CanonicalUrl(string path) => Products.Total == 0 || Query.Q != null || Query.Categories.Length > 1 || Query.Sizes.Length > 0 || Query.Colors.Length > 0
        || Query.MinPrice != null || Query.MaxPrice != null ? null : (Query with { Sort = ShopQuery.Newest }).ToUrl(path);

    /// <summary>Seçilmiş filterlər və hər birini silən vəziyyət.</summary>
    public IReadOnlyList<(string Label, ShopQuery Without)> ActiveFilters
    {
        get
        {
            var query = Query with { Page = 1 };
            var result = new List<(string, ShopQuery)>();
            static string[] Except(string[] values, string value) => values.Where(v => v != value).ToArray();
            foreach (var slug in query.Categories) result.Add((Categories.First(c => c.Slug == slug).Name, query with { Categories = Except(query.Categories, slug) }));
            foreach (var size in query.Sizes) result.Add(($"Ölçü {size}", query with { Sizes = Except(query.Sizes, size) }));
            foreach (var slug in query.Colors) result.Add((Colors.First(c => c.Slug == slug).Name, query with { Colors = Except(query.Colors, slug) }));
            if (query.MinPrice is { } min) result.Add(($"{DisplayText.Count(min)} {Currency}-dən", query with { MinPrice = null }));
            if (query.MaxPrice is { } max) result.Add(($"{DisplayText.Count(max)} {Currency}-dək", query with { MaxPrice = null }));
            if (query.OnlyNew) result.Add(("Yenilər", query with { OnlyNew = false }));
            if (query.OnlySale) result.Add(("Endirimdə", query with { OnlySale = false }));
            if (query.Q != null) result.Add(($"“{query.Q}”", query with { Q = null }));
            return result;
        }
    }

    /// <summary>1 … 4 5 [6] 7 8 … 20; null buraxılmış aralıqdır.</summary>
    public IEnumerable<int?> PageNumbers
    {
        get
        {
            var previous = 0;
            for (var page = 1; page <= Products.PageCount; page++)
            {
                if (page != 1 && page != Products.PageCount && Math.Abs(page - Products.Page) > 2) continue;
                if (page - previous > 1) yield return null;
                yield return page;
                previous = page;
            }
        }
    }
}

public record ProductDetails(int Id, string Name, string Slug, string Description, decimal Price, decimal? OldPrice, Gender Gender,
    string CategoryName, string CategorySlug, IReadOnlyList<ProductPhoto> Images, IReadOnlyList<VariantOption> Variants);
public record ProductPhoto(string Url, string? AltText);
public record VariantOption(int Id, string ColorSlug, string ColorName, string ColorHex, string Size, int SizeOrder, int Stock);
public record ProductPageViewModel(ProductDetails Product, IReadOnlyList<ProductCard> Related)
{
    public ReviewSection Reviews { get; init; } = null!;
}

public record SearchViewModel(string Q, int Total, IReadOnlyList<ProductCard> Items);
