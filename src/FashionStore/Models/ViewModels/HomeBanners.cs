namespace FashionStore.Models.ViewModels;

public record HomeBanner(string Title, string? Subtitle, string ImageUrl, string AltText, string? LinkUrl = null, string? LinkText = null);

/// <summary>Promo null olanda bölmə göstərilmir.</summary>
public record HomeBanners(HomeBanner Hero, HomeBanner Women, HomeBanner Men, HomeBanner? Promo);
