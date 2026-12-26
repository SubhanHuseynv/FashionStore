namespace FashionStore.Extensions;

/// <summary>LIKE şablonu. İstifadəçinin yazdığı % və _ adi simvol kimi axtarılır.</summary>
public static class SearchPattern
{
    public const string Escape = "\\";
    private const int MaxLength = 100;

    /// <summary>Product.SearchText üçün: "Köynək" -> "%koynek%". Boş axtarış null verir.</summary>
    public static string? Create(string? text) => string.IsNullOrWhiteSpace(text) ? null : CreateRaw(SlugHelper.Normalize(text));

    public static string CreateRaw(string text)
    {
        text = text.Replace("\0", "").Trim(); // PostgreSQL mətndə sıfır baytı qəbul etmir
        if (text.Length > MaxLength) text = text[..MaxLength];
        return "%" + text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
    }
}
