using FashionStore.Data.Seed;
using FashionStore.Extensions;

namespace FashionStore.Tests;

public class DemoCatalogTests
{
    private readonly DemoCatalog _catalog = DemoCatalog.Load();

    [Fact]
    public void Has_40_products_split_evenly_between_genders()
    {
        Assert.Equal(40, _catalog.Products.Count);
        Assert.Equal(20, _catalog.Products.Count(p => p.Gender == "women"));
        Assert.Equal(20, _catalog.Products.Count(p => p.Gender == "men"));
    }

    [Fact]
    public void Keys_names_slugs_and_main_photos_are_unique()
    {
        Assert.Equal(40, _catalog.Products.Select(p => p.Key).Distinct().Count());
        Assert.Equal(40, _catalog.Products.Select(p => p.Name).Distinct().Count());
        Assert.Equal(40, _catalog.Products.Select(p => p.Slug).Distinct().Count());
        Assert.Equal(40, _catalog.Products.Select(p => p.Images[0]).Distinct().Count());
    }

    [Fact]
    public void Every_product_is_complete_and_consistent()
    {
        Assert.All(_catalog.Products, p =>
        {
            Assert.Equal(SlugHelper.Create(p.Name), p.Slug);
            Assert.Contains(_catalog.Categories, c => c.Key == p.Category);
            Assert.True(p.Price > 0 && (p.OldPrice == null || p.OldPrice > p.Price), p.Name);
            Assert.NotEmpty(p.Images);
            Assert.True(p.Sizes.Count > 0 && p.Sizes.All(_catalog.Sizes.Contains), p.Name);
            Assert.True(p.Colors.Count > 0 && p.Colors.All(c => _catalog.Colors.Any(x => x.Key == c)), p.Name);
            Assert.True(p.Description.Length > 40, p.Name);
        });
    }
}
