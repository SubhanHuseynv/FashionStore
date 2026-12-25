using System.Text.RegularExpressions;

namespace FashionStore.Extensions;

/// <summary>Azərbaycan mobil və şəhər nömrələri. Qayda forms.js faylındakı "phone" ilə eynidir.</summary>
public static class PhoneNumbers
{
    private static readonly Regex Local = new(@"^(10|12|50|51|55|60|70|77|99)[0-9]{7}$", RegexOptions.CultureInvariant);

    /// <summary>"050 123 45 67" və "+994 50 123 45 67" -> "+994501234567"; səhv nömrədə null.</summary>
    public static string? Normalize(string? value)
    {
        if (value == null || value.Length > 30) return null;
        var digits = Regex.Replace(value, "[^0-9]", "");
        if (digits.StartsWith("994")) digits = digits[3..];
        if (digits.StartsWith('0')) digits = digits[1..];
        return Local.IsMatch(digits) ? "+994" + digits : null;
    }
}
