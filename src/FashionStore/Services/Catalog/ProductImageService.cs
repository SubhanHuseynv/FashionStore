using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

/// <summary>
/// Məhsulun şəkilləri. Hər əməliyyat məhsul sətrini kilidləyir: iki admin eyni anda işləsə də sıra və əsas şəkil düzgün qalır.
/// </summary>
public class ProductImageService
{
    public const int MaxImages = 12;
    private const string NotFound = "Şəkil tapılmadı.";

    private readonly ApplicationDbContext _db;
    private readonly ImageUploader _uploader;

    public ProductImageService(ApplicationDbContext db, ImageUploader uploader)
    {
        _db = db;
        _uploader = uploader;
    }

    public async Task<OperationResult> AddAsync(int productId, IReadOnlyCollection<IFormFile> files, CancellationToken cancellationToken)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId, cancellationToken)) return OperationResult.Fail("Məhsul tapılmadı.");
        var (result, saved) = await _uploader.SaveAsync(files, "products", cancellationToken);
        if (!result.Succeeded) return result;

        return await ChangeAsync(productId, saved, (product, images) =>
        {
            if (images.Count + saved.Count > MaxImages) return Task.FromResult(OperationResult.Fail($"Bir məhsulun ən çoxu {MaxImages} şəkli ola bilər."));
            var hasMain = images.Any(i => i.IsMain);
            foreach (var file in saved)
            {
                var image = new ProductImage
                {
                    ProductId = productId, ImageUrl = file.Url, PublicId = file.PublicId, AltText = product.Name, IsMain = !hasMain, DisplayOrder = images.Count
                };
                hasMain = true;
                images.Add(image);
                _db.ProductImages.Add(image);
            }
            return Task.FromResult(OperationResult.Success);
        });
    }

    /// <summary>Alternativ mətni yeniləyir; fayl verilibsə şəkli əvəz edir, yeri və əsas olması qalır.</summary>
    public async Task<OperationResult> UpdateAsync(int productId, int imageId, ProductImageForm form, CancellationToken cancellationToken)
    {
        if (!await _db.ProductImages.AnyAsync(i => i.Id == imageId && i.ProductId == productId, cancellationToken)) return OperationResult.Fail(NotFound);
        var saved = new List<StoredImage>();
        if (form.File != null)
        {
            (var result, saved) = await _uploader.SaveAsync(new[] { form.File }, "products", cancellationToken);
            if (!result.Succeeded) return result;
        }

        string? replaced = null;
        var changed = await ChangeAsync(productId, saved, (product, images) =>
        {
            var image = images.Find(i => i.Id == imageId);
            if (image == null) return Task.FromResult(OperationResult.Fail(NotFound));
            image.AltText = string.IsNullOrWhiteSpace(form.AltText) ? product.Name : form.AltText.Trim();
            if (saved.Count > 0)
            {
                replaced = image.PublicId;
                image.ImageUrl = saved[0].Url;
                image.PublicId = saved[0].PublicId;
            }
            return Task.FromResult(OperationResult.Success);
        });
        if (changed.Succeeded) await _uploader.DeleteAsync(new[] { replaced });
        return changed;
    }

    public Task<OperationResult> SetMainAsync(int productId, int imageId) => ChangeAsync(productId, null, async (_, images) =>
    {
        var image = images.Find(i => i.Id == imageId);
        if (image == null) return OperationResult.Fail(NotFound);
        // Unikal indeks eyni anda iki əsas şəklə icazə vermir, ona görə əvvəl köhnəsi çıxarılır
        images.ForEach(i => i.IsMain = false);
        await _db.SaveChangesAsync();
        image.IsMain = true;
        return OperationResult.Success;
    });

    /// <param name="step">-1 əvvələ, 1 sona doğru.</param>
    public Task<OperationResult> MoveAsync(int productId, int imageId, int step) => ChangeAsync(productId, null, (_, images) =>
    {
        var index = images.FindIndex(i => i.Id == imageId);
        if (index < 0) return Task.FromResult(OperationResult.Fail(NotFound));
        var target = index + Math.Sign(step);
        if (target >= 0 && target < images.Count) (images[index], images[target]) = (images[target], images[index]);
        return Task.FromResult(OperationResult.Success);
    });

    public async Task<OperationResult> DeleteAsync(int productId, int imageId)
    {
        string? file = null;
        var result = await ChangeAsync(productId, null, async (product, images) =>
        {
            var image = images.Find(i => i.Id == imageId);
            if (image == null) return OperationResult.Fail(NotFound);
            if (images.Count == 1 && product.IsActive) return OperationResult.Fail("Satışda olan məhsulun son şəkli silinmir. Əvvəl yeni şəkil əlavə edin.");
            file = image.PublicId;
            images.Remove(image);
            _db.ProductImages.Remove(image);
            if (!image.IsMain || images.Count == 0) return OperationResult.Success;
            await _db.SaveChangesAsync();
            images[0].IsMain = true;
            return OperationResult.Success;
        });
        if (result.Succeeded) await _uploader.DeleteAsync(new[] { file });
        return result;
    }

    /// <param name="uploaded">Dəyişiklik alınmasa silinməli olan yeni fayllar.</param>
    private async Task<OperationResult> ChangeAsync(int productId, IEnumerable<StoredImage>? uploaded, Func<Product, List<ProductImage>, Task<OperationResult>> change)
    {
        var result = OperationResult.Fail("Məhsul tapılmadı.");
        try
        {
            await using var transaction = await _db.Database.BeginTransactionAsync();
            var product = (await _db.Products.FromSqlInterpolated($"SELECT *, xmin FROM \"Products\" WHERE \"Id\" = {productId} FOR UPDATE").ToListAsync()).SingleOrDefault();
            if (product != null)
            {
                var images = await _db.ProductImages.Where(i => i.ProductId == productId).OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id).ToListAsync();
                result = await change(product, images);
                if (result.Succeeded)
                {
                    for (var i = 0; i < images.Count; i++) images[i].DisplayOrder = i;
                    await _db.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
            }
            return result;
        }
        catch
        {
            result = OperationResult.Fail("");
            throw;
        }
        finally
        {
            if (!result.Succeeded && uploaded != null) await _uploader.DeleteAsync(uploaded.Select(i => (string?)i.PublicId));
        }
    }
}
