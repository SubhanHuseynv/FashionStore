namespace FashionStore.Services.Images;

/// <summary>Yüklənən faylı yoxlayır və saxlayır. Növ fayl adına və ya brauzerin bildirdiyinə görə yox, məzmununa görə müəyyən olunur.</summary>
public class ImageUploader
{
    public const int MaxFileMegabytes = 5;
    public const int MaxFilesPerUpload = 10;
    /// <summary>Bir sorğunun ölçüsü: bütün fayllar və formanın qalan hissəsi.</summary>
    public const long MaxRequestBytes = (MaxFileMegabytes * MaxFilesPerUpload + 1) * 1024L * 1024L;
    public const string Accept = "image/jpeg,image/png,image/webp";

    private readonly IImageStorage _storage;
    private readonly ILogger<ImageUploader> _logger;

    public ImageUploader(IImageStorage storage, ILogger<ImageUploader> logger)
    {
        _storage = storage;
        _logger = logger;
    }

    public static string? DetectExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return ".jpg";
        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (header.Length >= 12 && header.StartsWith(new byte[] { 0x52, 0x49, 0x46, 0x46 }) && header.Slice(8, 4).SequenceEqual(new byte[] { 0x57, 0x45, 0x42, 0x50 })) return ".webp";
        return null;
    }

    /// <summary>Ya hamısı saxlanır, ya heç biri: birində xəta olsa əvvəlkilər silinir.</summary>
    public async Task<(OperationResult Result, List<StoredImage> Images)> SaveAsync(IReadOnlyCollection<IFormFile> files, string folder, CancellationToken cancellationToken)
    {
        var saved = new List<StoredImage>();
        if (files.Count == 0) return (OperationResult.Fail("Şəkil seçin."), saved);
        if (files.Count > MaxFilesPerUpload) return (OperationResult.Fail($"Bir dəfəyə ən çoxu {MaxFilesPerUpload} şəkil yükləmək olar."), saved);

        var extensions = new List<string>();
        foreach (var file in files)
        {
            if (file.Length > MaxFileMegabytes * 1024 * 1024) return (OperationResult.Fail($"Hər şəkil ən çoxu {MaxFileMegabytes} MB ola bilər."), saved);
            var extension = await DetectExtensionAsync(file, cancellationToken);
            if (extension == null) return (OperationResult.Fail("Yalnız JPG, PNG və WebP şəkil yükləmək olar."), saved);
            extensions.Add(extension);
        }

        try
        {
            foreach (var (file, extension) in files.Zip(extensions))
            {
                await using var stream = file.OpenReadStream();
                saved.Add(await _storage.SaveAsync(stream, folder, extension, cancellationToken));
            }
            return (OperationResult.Success, saved);
        }
        catch (Exception exception)
        {
            await DeleteAsync(saved.Select(i => (string?)i.PublicId));
            if (exception is not ImageStorageException) throw;
            _logger.LogError(exception, "Şəkil yüklənmədi");
            return (OperationResult.Fail(exception.Message), new List<StoredImage>());
        }
    }

    /// <summary>Bazada artıq istifadə olunmayan faylları silir. Xəta əməliyyatı pozmur: qalan fayl yalnız yer tutur.</summary>
    public async Task DeleteAsync(IEnumerable<string?> publicIds)
    {
        foreach (var publicId in publicIds)
        {
            if (publicId == null) continue; // demo şəkillər kənar ünvandadır
            try
            {
                await _storage.DeleteAsync(publicId);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Şəkil faylı silinmədi: {PublicId}", publicId);
            }
        }
    }

    private static async Task<string?> DetectExtensionAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        int read = 0, count;
        while (read < header.Length && (count = await stream.ReadAsync(header.AsMemory(read), cancellationToken)) > 0) read += count;
        return DetectExtension(header.AsSpan(0, read));
    }
}
