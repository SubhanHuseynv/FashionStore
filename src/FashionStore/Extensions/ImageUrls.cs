namespace FashionStore.Extensions;

public static class ImageUrls
{
    private const string CloudinaryUpload = "/image/upload/";

    /// <summary>Şəklin göstəriləcək enə uyğun kiçik variantı. Lokal fayl olduğu kimi qalır.</summary>
    public static string Sized(string url, int width)
    {
        if (url.StartsWith("https://images.unsplash.com/", StringComparison.Ordinal) && !url.Contains('?'))
            return $"{url}?auto=format&fit=crop&w={width}&q=75";
        var upload = url.StartsWith("https://res.cloudinary.com/", StringComparison.Ordinal) ? url.IndexOf(CloudinaryUpload, StringComparison.Ordinal) : -1;
        return upload < 0 ? url : url.Insert(upload + CloudinaryUpload.Length, $"c_limit,f_auto,q_auto,w_{width}/");
    }
}
