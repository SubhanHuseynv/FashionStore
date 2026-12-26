using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;

namespace FashionStore.Services.Marketing;

/// <summary>Məhsul və onun hazırkı qiyməti. OldPrice yalnız endirim olanda doludur.</summary>
public class PricedProduct
{
    public Product Product { get; set; } = null!;
    public decimal RegularPrice { get; set; }
    public decimal Price { get; set; }
}

public static class Pricing
{
    /// <summary>
    /// Satış qiymətinin yeganə mənbəyi: kart, məhsul səhifəsi, filter, səbət və sifariş buradan oxuyur.
    /// Kampaniya endirimi endirimsiz qiymətdən hesablanır, məhsulun öz endirimi ilə və başqa kampaniya ilə toplanmır: ən aşağı qiymət qalır.
    /// </summary>
    public static IQueryable<PricedProduct> WithPrices(this IQueryable<Product> products, ApplicationDbContext db)
    {
        var now = DateTime.UtcNow;
        return products.Select(p => new PricedProduct
        {
            Product = p,
            RegularPrice = p.OldPrice ?? p.Price,
            Price = Math.Min(p.Price, db.CampaignProducts
                .Where(c => c.ProductId == p.Id && c.Campaign.IsActive && c.Campaign.StartsAt <= now && c.Campaign.EndsAt > now)
                .Select(c => c.Campaign.DiscountType == DiscountType.Percentage
                    ? Math.Round((p.OldPrice ?? p.Price) * (100 - c.Campaign.DiscountValue) / 100, 2)
                    : (p.OldPrice ?? p.Price) - c.Campaign.DiscountValue)
                .Where(price => price > 0) // məhsul sonradan ucuzlaşıbsa, sabit endirim qiyməti sıfıra endirmir
                .Min(price => (decimal?)price) ?? p.Price)
        });
    }
}
