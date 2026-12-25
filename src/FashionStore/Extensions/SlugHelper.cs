using System.Globalization;
using System.Text;

namespace FashionStore.Extensions;

public static class SlugHelper
{
    private static readonly CultureInfo Azerbaijani = CultureInfo.GetCultureInfo("az-Latn-AZ");

    /// <summary>Kiçik hərf və Azərbaycan hərflərinin sadə qarşılığı: "Köynək" -> "koynek".</summary>
    public static string Normalize(string text)
    {
        // "I" -> "ı", "İ" -> "i": invariant kiçiltmə bu iki hərfi səhv çevirir
        var lower = text.ToLower(Azerbaijani).Normalize(NormalizationForm.FormC);
        var result = new StringBuilder(lower.Length);
        foreach (var c in lower)
        {
            result.Append(c switch
            {
                'ə' => 'e', 'ı' => 'i', 'ö' => 'o', 'ü' => 'u', 'ş' => 's', 'ç' => 'c', 'ğ' => 'g',
                _ => c
            });
        }
        return result.ToString();
    }

    /// <summary>"Qolsuz kətan don" -> "qolsuz-ketan-don".</summary>
    public static string Create(string text)
    {
        var slug = new StringBuilder(text.Length);
        foreach (var c in Normalize(text))
        {
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9')) slug.Append(c);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }
        return slug.ToString().TrimEnd('-');
    }
}
