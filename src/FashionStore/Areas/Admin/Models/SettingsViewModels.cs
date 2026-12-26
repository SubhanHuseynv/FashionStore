using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FashionStore.Areas.Admin.Models;

public class SettingsForm
{
    public static readonly string[] Currencies = { "AZN", "USD", "EUR", "TRY", "GEL" };

    public string? StoreName { get; set; }
    public IFormFile? Logo { get; set; }
    public bool RemoveLogo { get; set; }
    public string? ContactEmail { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? WorkingHours { get; set; }
    public string? InstagramUrl { get; set; }
    public decimal? FreeDeliveryThreshold { get; set; }
    public string? Currency { get; set; }
    public int? ReturnPeriodDays { get; set; }
    public int? LowStockThreshold { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? SaleColor { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }

    [BindNever] public string? LogoUrl { get; set; }
    /// <summary>Sifarişlərdə valyuta ayrıca saxlanmır: ilk sifarişdən sonra dəyişsəydi, köhnə məbləğlər başqa valyutada görünərdi.</summary>
    [BindNever] public bool IsCurrencyLocked { get; set; }
}

public record DeliveryRow(int Id, string Name, string? Description, decimal Price, int CityCount, int DisplayOrder, bool IsActive);

public class DeliveryForm
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public decimal? Price { get; set; }
    public int? DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Hər sətirdə bir şəhər.</summary>
    public string? Cities { get; set; }

    public IReadOnlyList<string> CityNames => (Cities ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
