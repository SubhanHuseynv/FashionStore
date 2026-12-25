using FashionStore.Models.Entities;

namespace FashionStore.Services.Catalog;

public static class CatalogQueries
{
    /// <summary>Müştərinin görə və ala bildiyi məhsullar. Mağaza, səbət və istək siyahısı eyni qaydadan istifadə edir.</summary>
    public static IQueryable<Product> Visible(this IQueryable<Product> products) => products.Where(p => p.IsActive && !p.IsDeleted
        && p.Category.IsActive && (p.Category.ParentCategory == null || p.Category.ParentCategory.IsActive));
}
