namespace FashionStore.Extensions;

public static class ImageUrls
{
    private const string CloudinaryUpload = "/image/upload/";

    /// <summary>Məhsul şəklinin (3:4) göstəriləcək enə uyğun variantı. Lokal fayl olduğu kimi qalır.</summary>
    public static string Sized(string url, int width)
    {
        if (url.StartsWith("https://images.unsplash.com/", StringComparison.Ordinal))
            return $"{url}{(url.Contains('?') ? "&" : "?auto=format&q=75&fit=crop&")}w={width}&h={width * 4 / 3}";
        var upload = url.StartsWith("https://res.cloudinary.com/", StringComparison.Ordinal) ? url.IndexOf(CloudinaryUpload, StringComparison.Ordinal) : -1;
        return upload < 0 ? url : url.Insert(upload + CloudinaryUpload.Length, $"c_limit,f_auto,q_auto,w_{width}/");
    }

    /// <summary>srcset dəyəri; ölçüsü dəyişməyən lokal fayl üçün null.</summary>
    public static string? SrcSet(string url) =>
        Sized(url, 400) == url ? null : string.Join(", ", new[] { 400, 700, 1100 }.Select(w => $"{Sized(url, w)} {w}w"));
}
