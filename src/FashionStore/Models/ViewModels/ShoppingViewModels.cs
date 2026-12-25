namespace FashionStore.Models.ViewModels;

/// <summary>Qiymət və stok hər oxunuşda bazadan gəlir. Quantity alına bilən saydır: satışda olmayan sətirdə 0. Məhsulun səhifəsi yoxdursa, Slug null-dur.</summary>
public record CartLine(int VariantId, string Name, string? Slug, string Color, string Size, decimal Price, string? Image,
    int Quantity, int MaxQuantity, string? Notice)
{
    public bool IsAvailable => MaxQuantity > 0;
    public decimal LineTotal => Price * Quantity;
}

public record CartViewModel(IReadOnlyList<CartLine> Lines, decimal? FreeDeliveryFrom)
{
    public int Count => Lines.Sum(l => l.Quantity);
    public decimal Subtotal => Lines.Sum(l => l.LineTotal);
    public bool IsDeliveryFree => Subtotal >= FreeDeliveryFrom;
}

/// <summary>Message müştəriyə göstərilir: niyə alınmadı və ya say niyə azaldıldı.</summary>
public record CartChange(bool Succeeded, string? Message = null);

public record HeaderViewModel(Navigation Navigation, int CartCount, IReadOnlyList<int> WishlistIds, string? RequestToken);
