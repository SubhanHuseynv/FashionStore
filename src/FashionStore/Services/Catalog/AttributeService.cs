using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

/// <summary>Variantlarda istifadə olunan rəng və ölçülər.</summary>
public class AttributeService
{
    private readonly ApplicationDbContext _db;

    public AttributeService(ApplicationDbContext db) => _db = db;

    public async Task<AttributesViewModel> GetAsync(CancellationToken cancellationToken) => new(
        await _db.Colors.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new ColorRow(c.Id, c.Name, c.HexCode, c.DisplayOrder, _db.ProductVariants.Any(v => v.ColorId == c.Id))).ToListAsync(cancellationToken),
        await _db.Sizes.OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
            .Select(s => new SizeRow(s.Id, s.Name, s.DisplayOrder, _db.ProductVariants.Any(v => v.SizeId == s.Id))).ToListAsync(cancellationToken));

    /// <param name="id">0 yeni rəngdir.</param>
    public async Task<OperationResult> SaveColorAsync(int id, ColorForm form)
    {
        var color = id == 0 ? new Color() : await _db.Colors.FindAsync(id);
        if (color == null) return OperationResult.Fail("Rəng tapılmadı.");
        color.Name = form.Name!.Trim();
        color.Slug = SlugHelper.Create(color.Name);
        if (color.Slug.Length == 0) return OperationResult.Fail("Rəngin adında hərf olmalıdır.");
        color.HexCode = form.HexCode!.ToLowerInvariant();
        color.DisplayOrder = form.DisplayOrder ?? 0;
        if (id == 0) _db.Colors.Add(color);
        return await SaveAsync("Bu adda rəng artıq var.");
    }

    public async Task<OperationResult> SaveSizeAsync(int id, SizeForm form)
    {
        var size = id == 0 ? new Size() : await _db.Sizes.FindAsync(id);
        if (size == null) return OperationResult.Fail("Ölçü tapılmadı.");
        size.Name = form.Name!.Trim();
        size.DisplayOrder = form.DisplayOrder ?? 0;
        if (id == 0) _db.Sizes.Add(size);
        return await SaveAsync("Bu ölçü artıq var.");
    }

    public async Task<OperationResult> DeleteColorAsync(int id)
    {
        if (await _db.Colors.FindAsync(id) is not { } color) return OperationResult.Fail("Rəng tapılmadı.");
        _db.Colors.Remove(color);
        return await SaveAsync();
    }

    public async Task<OperationResult> DeleteSizeAsync(int id)
    {
        if (await _db.Sizes.FindAsync(id) is not { } size) return OperationResult.Fail("Ölçü tapılmadı.");
        _db.Sizes.Remove(size);
        return await SaveAsync();
    }

    private async Task<OperationResult> SaveAsync(string duplicate = "")
    {
        try
        {
            await _db.SaveChangesAsync();
            return OperationResult.Success;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return OperationResult.Fail(duplicate);
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            return OperationResult.Fail("Məhsullarda istifadə olunduğu üçün silinmir.");
        }
    }
}
