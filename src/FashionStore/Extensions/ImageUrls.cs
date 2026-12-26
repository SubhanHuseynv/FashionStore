namespace FashionStore.Extensions;

public static class ImageUrls
{
    private const string CloudinaryUpload = "/image/upload/";

    /// <summary>Şəklin göstəriləcək enə uyğun variantı. Lokal fayl olduğu kimi qalır.</summary>
    /// <param name="ratio">Hündürlüyün enə nisbəti; məhsul şəkli 3:4-dür.</param>
    public static string Sized(string url, int width, decimal ratio = 4m / 3)
    {
        if (url.StartsWith("https://images.unsplash.com/", StringComparison.Ordinal))
            return $"{url}{(url.Contains('?') ? "&" : "?auto=format&q=75&fit=crop&")}w={width}&h={(int)(width * ratio + .01m)}";
        var upload = url.StartsWith("https://res.cloudinary.com/", StringComparison.Ordinal) ? url.IndexOf(CloudinaryUpload, StringComparison.Ordinal) : -1;
        return upload < 0 ? url : url.Insert(upload + CloudinaryUpload.Length, $"c_limit,f_auto,q_auto,w_{width}/");
    }

    /// <summary>srcset dəyəri; ölçüsü dəyişməyən lokal fayl üçün null.</summary>
    public static string? SrcSet(string url) => SrcSet(url, 4m / 3, 400, 700, 1100);

    public static string? SrcSet(string url, decimal ratio, params int[] widths) =>
        Sized(url, widths[0], ratio) == url ? null : string.Join(", ", widths.Select(w => $"{Sized(url, w, ratio)} {w}w"));
}
