using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;

namespace FashionStore.Services.Images;

public record StoredImage(string Url, string PublicId);

/// <summary>Şəkil xidməti cavab vermir və ya qurulmayıb. Mətn adminə göstərilir, ona görə texniki məlumat daşımır.</summary>
public class ImageStorageException : Exception
{
    public ImageStorageException(string message, Exception? inner = null) : base(message, inner) { }
}

public interface IImageStorage
{
    /// <param name="folder">Məsələn, "products".</param>
    /// <param name="extension">Məzmundan müəyyən olunmuş uzantı; istifadəçinin fayl adı istifadə edilmir.</param>
    Task<StoredImage> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken);

    Task DeleteAsync(string publicId);
}

public class CloudinaryOptions
{
    public string? CloudName { get; set; }
    public string? ApiKey { get; set; }
    public string? ApiSecret { get; set; }
    /// <summary>Bir Cloudinary hesabında bir neçə mağaza ola bilər.</summary>
    public string Folder { get; set; } = "fashionstore";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(CloudName) && !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ApiSecret);
}

public class CloudinaryImageStorage : IImageStorage
{
    private const int MaxSide = 2000;

    private readonly CloudinaryOptions _options;
    private readonly Cloudinary? _cloudinary;

    public CloudinaryImageStorage(IOptions<CloudinaryOptions> options)
    {
        _options = options.Value;
        if (!_options.IsConfigured) return;
        _cloudinary = new Cloudinary(new Account(_options.CloudName, _options.ApiKey, _options.ApiSecret));
        _cloudinary.Api.Secure = true;
    }

    private Cloudinary Client => _cloudinary ?? throw new ImageStorageException("Şəkil xidməti qurulmayıb. Cloudinary ayarlarını təyin edin.");

    public async Task<StoredImage> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken)
    {
        var client = Client;
        var name = Guid.NewGuid().ToString("N");
        try
        {
            var result = await client.UploadAsync(new ImageUploadParams
            {
                File = new FileDescription(name + extension, content),
                PublicId = $"{_options.Folder}/{folder}/{name}",
                Overwrite = false,
                // Çox böyük şəkil kiçildilir; yenidən kodlaşma telefonun yazdığı GPS və digər metadata-nı da silir
                Transformation = new Transformation().Width(MaxSide).Height(MaxSide).Crop("limit")
            }, cancellationToken);
            if (result.Error != null || result.SecureUrl == null)
                throw new ImageStorageException("Şəkil yüklənmədi. Faylın zədəli olmadığını yoxlayıb yenidən cəhd edin.", new InvalidOperationException(result.Error?.Message));
            return new StoredImage(result.SecureUrl.ToString(), result.PublicId);
        }
        catch (Exception exception) when (exception is not ImageStorageException and not OperationCanceledException)
        {
            throw new ImageStorageException("Şəkil xidməti cavab vermir. Bir az sonra yenidən cəhd edin.", exception);
        }
    }

    public async Task DeleteAsync(string publicId)
    {
        var result = await Client.DestroyAsync(new DeletionParams(publicId) { Invalidate = true });
        if (result.Error != null) throw new ImageStorageException("Şəkil silinmədi.", new InvalidOperationException(result.Error.Message));
    }
}

/// <summary>Development üçün: wwwroot/uploads (git-ə düşmür).</summary>
public class LocalImageStorage : IImageStorage
{
    private const string RootFolder = "uploads";
    private readonly string _root;

    public LocalImageStorage(IWebHostEnvironment environment) =>
        _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "wwwroot", RootFolder)) + Path.DirectorySeparatorChar;

    public async Task<StoredImage> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken)
    {
        var publicId = $"{folder}/{Guid.NewGuid():N}{extension}";
        var path = Resolve(publicId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, cancellationToken);
        return new StoredImage($"/{RootFolder}/{publicId}", publicId);
    }

    public Task DeleteAsync(string publicId)
    {
        File.Delete(Resolve(publicId));
        return Task.CompletedTask;
    }

    private string Resolve(string publicId)
    {
        var path = Path.GetFullPath(Path.Combine(_root, publicId));
        return path.StartsWith(_root, StringComparison.OrdinalIgnoreCase) ? path : throw new ImageStorageException("Şəkil tapılmadı.");
    }
}
