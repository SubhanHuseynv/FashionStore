using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Catalog;
using FashionStore.Services.Images;
using Microsoft.AspNetCore.Mvc;

namespace FashionStore.Areas.Admin.Controllers;

[Route("admin/mehsullar/{id:int}/sekiller")]
public class ProductImagesController : AdminController
{
    private readonly ProductImageService _images;

    public ProductImagesController(ProductImageService images) => _images = images;

    [HttpPost("")]
    [RequestSizeLimit(ImageUploader.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageUploader.MaxRequestBytes)]
    public async Task<IActionResult> Add(int id, List<IFormFile> files, CancellationToken cancellationToken)
    {
        Notify(await _images.AddAsync(id, files, cancellationToken), "Şəkillər əlavə olundu.");
        return Back(id);
    }

    [HttpPost("{imageId:int}")]
    public async Task<IActionResult> Update(int id, int imageId, ProductImageForm form, CancellationToken cancellationToken)
    {
        if (!NotifyInvalid()) Notify(await _images.UpdateAsync(id, imageId, form, cancellationToken), "Şəkil yadda saxlandı.");
        return Back(id);
    }

    [HttpPost("{imageId:int}/esas")]
    public async Task<IActionResult> SetMain(int id, int imageId)
    {
        Notify(await _images.SetMainAsync(id, imageId), "Əsas şəkil dəyişdi.");
        return Back(id);
    }

    [HttpPost("{imageId:int}/sira")]
    public async Task<IActionResult> Move(int id, int imageId, int step)
    {
        Notify(await _images.MoveAsync(id, imageId, step), "Şəkillərin sırası dəyişdi.");
        return Back(id);
    }

    [HttpPost("{imageId:int}/sil")]
    public async Task<IActionResult> Delete(int id, int imageId)
    {
        Notify(await _images.DeleteAsync(id, imageId), "Şəkil silindi.");
        return Back(id);
    }

    private IActionResult Back(int id) => RedirectToAction("Edit", "Products", new { id }, "sekiller");
}
