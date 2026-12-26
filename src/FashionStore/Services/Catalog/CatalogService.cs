using System.Linq.Expressions;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Marketing;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

/// <summary>Müştərinin gördüyü kataloq. Gizli, arxivlənmiş və ya gizli kateqoriyadakı məhsul heç bir metoddan qayıtmır.</summary>
public class CatalogService
{
    public const int PageSize = 12;
    private const int BestSellerCount = 8;
    private const int MaxSitemapProducts = 45_000; // bir sitemap faylının həddi 50 000 ünvandır
    private const int MaxSearchTerms = 6;
    private const int MaxSearchLength = 100;

    private readonly ApplicationDbContext _db;
    private Navigation? _navigation;

    public CatalogService(ApplicationDbContext db) => _db = db;

    private IQueryable<Product> Visible => _db.Products.Visible();

    private Expression<Func<PricedProduct, ProductCard>> ToCard => x => new ProductCard(x.Product.Id, x.Product.Name, x.Product.Slug,
        x.Price, x.Price < x.RegularPrice ? x.RegularPrice : null, x.Product.IsNew,
        x.Product.Variants.Any(v => v.IsActive && v.StockQuantity > 0),
        x.Product.Images.OrderByDescending(i => i.IsMain).ThenBy(i => i.DisplayOrder).Select(i => i.ImageUrl).Take(2).ToList(),
        _db.Colors.Where(c => x.Product.Variants.Any(v => v.IsActive && v.ColorId == c.Id)).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Id)
            .Select(c => new ColorSwatch(c.Name, c.HexCode)).ToList());

    private Task<List<ProductCard>> CardsAsync(IQueryable<Product> query, int count, CancellationToken cancellationToken) =>
        CardsAsync(query.WithPrices(_db), count, cancellationToken);

    private Task<List<ProductCard>> CardsAsync(IQueryable<PricedProduct> query, int count, CancellationToken cancellationToken) =>
        query.Take(count).Select(ToCard).AsSingleQuery().ToListAsync(cancellationToken);

    public async Task<Navigation> GetNavigationAsync(CancellationToken cancellationToken)
    {
        if (_navigation != null) return _navigation;
        var used = await Visible.Select(p => new { p.Gender, CategoryId = p.Category.ParentCategoryId ?? p.CategoryId }).Distinct().ToListAsync(cancellationToken);
        var categories = await _db.Categories.Where(c => c.IsActive && c.ParentCategoryId == null).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new { c.Id, Link = new CategoryLink(c.Slug, c.Name) }).ToListAsync(cancellationToken);
        List<CategoryLink> For(Gender gender) => categories.Where(c => used.Any(u => u.Gender == gender && u.CategoryId == c.Id)).Select(c => c.Link).ToList();
        return _navigation = new Navigation(For(Gender.Women), For(Gender.Men));
    }

    public Task<List<SitemapProduct>> GetSitemapAsync(CancellationToken cancellationToken) =>
        Visible.OrderByDescending(p => p.Id).Take(MaxSitemapProducts).Select(p => new SitemapProduct(p.Slug, p.UpdatedAt)).ToListAsync(cancellationToken);

    public async Task<HomeViewModel> GetHomeAsync(CancellationToken cancellationToken)
    {
        IQueryable<Product> Featured(Gender gender) => Visible.Where(p => p.Gender == gender)
            .OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id);
        var women = await CardsAsync(Featured(Gender.Women), 2, cancellationToken);
        var men = await CardsAsync(Featured(Gender.Men), 4, cancellationToken);
        var fresh = await CardsAsync(Visible.Where(p => p.IsNew).OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id), 10, cancellationToken);

        var sold = _db.OrderItems.Where(i => i.Order.Status != OrderStatus.Cancelled);
        var shown = women.Concat(men).Select(p => p.Id).ToList(); // yuxarıdakı bölmələrdə görünənlər təkrarlanmır
        // Join vacibdir: satışda olma şərti GroupBy-dan əvvəl Any() ilə yazılanda EF Core 6 cəmi hər sətir üçün ayrıca alt-sorğu ilə hesablayır
        var top = await Visible.Where(p => !shown.Contains(p.Id)).Join(sold, p => p.Id, i => i.ProductId, (p, i) => new { p.Id, i.Quantity }).GroupBy(x => x.Id)
            .Select(g => new { Id = g.Key, Count = g.Sum(x => x.Quantity) }).OrderByDescending(g => g.Count).ThenByDescending(g => g.Id)
            .Take(BestSellerCount).ToListAsync(cancellationToken);
        var topIds = top.Select(t => t.Id).ToArray();
        var best = (await GetCardsAsync(topIds, cancellationToken)).ToList();
        // Satış azdırsa, qalan yerləri seçilmiş və yeni məhsullar tutur
        if (best.Count < BestSellerCount) best.AddRange(await CardsAsync(Visible.Where(p => !shown.Contains(p.Id) && !topIds.Contains(p.Id))
            .OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id), BestSellerCount - best.Count, cancellationToken));
        return new HomeViewModel(await GetNavigationAsync(cancellationToken), women, men, fresh, best, await sold.AnyAsync(cancellationToken),
            await Visible.WithPrices(_db).AnyAsync(p => p.Price < p.RegularPrice, cancellationToken));
    }

    public async Task<ShopViewModel> SearchAsync(ShopQuery query, CancellationToken cancellationToken)
    {
        // Seçim siyahıları: yalnız bu bölmədə satışda olan dəyərlər
        var scope = query.Gender is { } gender ? Visible.Where(p => p.Gender == gender) : Visible;
        var usedCategories = await scope.Select(p => p.CategoryId).Distinct().ToListAsync(cancellationToken);
        var all = await _db.Categories.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryNode(c.Id, c.Slug, c.Name, c.ParentCategoryId)).ToListAsync(cancellationToken);
        var children = all.Where(c => usedCategories.Contains(c.Id)).ToLookup(c => c.ParentId);
        var categories = all.Where(c => c.ParentId == null && (usedCategories.Contains(c.Id) || children[c.Id].Any()))
            .SelectMany(c => children[c.Id].Prepend(c)).ToList();
        var sizes = await _db.Sizes.Where(s => scope.SelectMany(p => p.Variants).Any(v => v.IsActive && v.SizeId == s.Id))
            .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name).Select(s => new { s.Id, s.Name }).ToListAsync(cancellationToken);
        var colors = await _db.Colors.Where(c => scope.SelectMany(p => p.Variants).Any(v => v.IsActive && v.ColorId == c.Id))
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).Select(c => new { c.Id, c.Slug, c.Name, c.HexCode }).ToListAsync(cancellationToken);

        query = Normalize(query) with
        {
            Categories = categories.Select(c => c.Slug).Where(query.Categories.Contains).ToArray(),
            Sizes = sizes.Select(s => s.Name).Where(query.Sizes.Contains).ToArray(),
            Colors = colors.Select(c => c.Slug).Where(query.Colors.Contains).ToArray()
        };

        var products = await MatchAsync(scope, query.Q, cancellationToken);
        if (query.Categories.Length > 0)
        {
            var ids = categories.Where(c => query.Categories.Contains(c.Slug)).Select(c => c.Id).ToList();
            products = products.Where(p => ids.Contains(p.CategoryId) || ids.Contains(p.Category.ParentCategoryId ?? 0));
        }
        if (query.Sizes.Length > 0 || query.Colors.Length > 0)
        {
            // Eyni variant həm ölçüyə, həm rəngə uyğun gəlməli və stokda olmalıdır
            var anySize = query.Sizes.Length == 0;
            var anyColor = query.Colors.Length == 0;
            var sizeIds = sizes.Where(s => query.Sizes.Contains(s.Name)).Select(s => s.Id).ToList();
            var colorIds = colors.Where(c => query.Colors.Contains(c.Slug)).Select(c => c.Id).ToList();
            products = products.Where(p => p.Variants.Any(v => v.IsActive && v.StockQuantity > 0
                && (anySize || sizeIds.Contains(v.SizeId)) && (anyColor || colorIds.Contains(v.ColorId))));
        }
        if (query.OnlyNew) products = products.Where(p => p.IsNew);
        var priced = products.WithPrices(_db);
        if (query.MinPrice is { } min) priced = priced.Where(p => p.Price >= min);
        if (query.MaxPrice is { } max) priced = priced.Where(p => p.Price <= max);
        if (query.OnlySale) priced = priced.Where(p => p.Price < p.RegularPrice);

        priced = query.Sort switch
        {
            ShopQuery.PriceAscending => priced.OrderBy(p => p.Price).ThenByDescending(p => p.Product.Id),
            ShopQuery.PriceDescending => priced.OrderByDescending(p => p.Price).ThenByDescending(p => p.Product.Id),
            _ => priced.OrderByDescending(p => p.Product.CreatedAt).ThenByDescending(p => p.Product.Id)
        };
        var total = await priced.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (total + PageSize - 1) / PageSize);
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = await CardsAsync(priced.Skip((page - 1) * PageSize), PageSize, cancellationToken);

        return new ShopViewModel(query with { Page = page }, new PagedList<ProductCard>(items, page, pageCount, total),
            categories.Select(c => new CategoryOption(c.Slug, c.Name, c.ParentId != null)).ToList(),
            sizes.Select(s => s.Name).ToList(), colors.Select(c => new ColorOption(c.Slug, c.Name, c.HexCode)).ToList());
    }

    /// <summary>Axtarış pəncərəsinin canlı nəticəsi.</summary>
    public async Task<SearchViewModel> SuggestAsync(string? text, int count, CancellationToken cancellationToken)
    {
        var q = CleanSearch(text);
        if (q == null || q.Length < 2) return new SearchViewModel("", 0, Array.Empty<ProductCard>());
        var products = await MatchAsync(Visible, q, cancellationToken);
        return new SearchViewModel(q, await products.CountAsync(cancellationToken),
            await CardsAsync(products.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id), count, cancellationToken));
    }

    public async Task<ProductPageViewModel?> GetProductAsync(string slug, CancellationToken cancellationToken)
    {
        var product = await Visible.Where(p => p.Slug == slug).Select(p => new { p.CategoryId, Details = new ProductDetails(
            p.Id, p.Name, p.Slug, p.Description, p.Price, p.OldPrice, p.Gender, p.Category.Name, p.Category.Slug,
            p.Images.OrderByDescending(i => i.IsMain).ThenBy(i => i.DisplayOrder).Select(i => new ProductPhoto(i.ImageUrl, i.AltText)).ToList(),
            p.Variants.Where(v => v.IsActive).OrderBy(v => v.Color.DisplayOrder).ThenBy(v => v.ColorId).ThenBy(v => v.Size.DisplayOrder).ThenBy(v => v.SizeId)
                .Select(v => new VariantOption(v.Id, v.Color.Slug, v.Color.Name, v.Color.HexCode, v.Size.Name, v.Size.DisplayOrder, v.StockQuantity)).ToList()) })
            .AsSplitQuery().SingleOrDefaultAsync(cancellationToken);
        if (product == null) return null;

        var (id, gender) = (product.Details.Id, product.Details.Gender);
        var related = await CardsAsync(Visible.Where(p => p.Id != id && p.Gender == gender)
            .OrderByDescending(p => p.CategoryId == product.CategoryId).ThenByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id), 4, cancellationToken);
        var price = await _db.Products.Where(p => p.Id == id).WithPrices(_db).Select(p => new { p.Price, p.RegularPrice }).SingleAsync(cancellationToken);
        return new ProductPageViewModel(product.Details with { Price = price.Price, OldPrice = price.Price < price.RegularPrice ? price.RegularPrice : null }, related);
    }

    /// <summary>Kartlar verilən id sırası ilə; satışda olmayanlar ötürülür.</summary>
    public async Task<IReadOnlyList<ProductCard>> GetCardsAsync(int[] ids, CancellationToken cancellationToken)
    {
        var cards = await CardsAsync(Visible.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id), ids.Length, cancellationToken);
        return cards.OrderBy(c => Array.IndexOf(ids, c.Id)).ToList();
    }

    private static ShopQuery Normalize(ShopQuery query)
    {
        var min = query.MinPrice > 0 ? query.MinPrice : null;
        var max = query.MaxPrice > 0 ? query.MaxPrice : null;
        if (min > max) (min, max) = (max, min);
        return query with
        {
            MinPrice = min, MaxPrice = max, Q = CleanSearch(query.Q),
            Sort = query.Sort is ShopQuery.PriceAscending or ShopQuery.PriceDescending ? query.Sort : ShopQuery.Newest
        };
    }

    private static string? CleanSearch(string? text)
    {
        if (text == null) return null;
        // PostgreSQL \0 simvolunu qəbul etmir; yarımçıq kəsilmiş emoji də normallaşdırmada xəta verir
        text = new string(text.Where(c => !char.IsControl(c) && !char.IsSurrogate(c)).Take(MaxSearchLength).ToArray()).Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>Hər söz adda, təsvirdə, kateqoriyada, rəngdə və ya bölmədə tapılmalıdır: "qara köynək", "qadin palto".</summary>
    private async Task<IQueryable<Product>> MatchAsync(IQueryable<Product> products, string? text, CancellationToken cancellationToken)
    {
        if (text == null) return products;
        var categories = await _db.Categories.Select(c => new { c.Id, c.Name }).ToListAsync(cancellationToken);
        var colors = await _db.Colors.Select(c => new { c.Id, c.Name }).ToListAsync(cancellationToken);
        foreach (var term in SlugHelper.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(MaxSearchTerms))
        {
            var pattern = SearchPattern.CreateRaw(term);
            var categoryIds = categories.Where(c => SlugHelper.Normalize(c.Name).Contains(term)).Select(c => c.Id).ToList();
            var colorIds = colors.Where(c => SlugHelper.Normalize(c.Name).Contains(term)).Select(c => c.Id).ToList();
            var women = SlugHelper.Normalize(Gender.Women.Name()) == term;
            var men = SlugHelper.Normalize(Gender.Men.Name()) == term;
            products = products.Where(p => EF.Functions.Like(p.SearchText, pattern, SearchPattern.Escape)
                || categoryIds.Contains(p.CategoryId)
                || p.Variants.Any(v => v.IsActive && colorIds.Contains(v.ColorId))
                || (women && p.Gender == Gender.Women) || (men && p.Gender == Gender.Men));
        }
        return products;
    }

    private record CategoryNode(int Id, string Slug, string Name, int? ParentId);
}
