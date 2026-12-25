using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

/// <summary>Kateqoriyalar ən çoxu iki səviyyəlidir, ona görə dövri əlaqə yarana bilmir.</summary>
public class CategoryService
{
    private readonly ApplicationDbContext _db;
    private readonly ImageUploader _images;

    public CategoryService(ApplicationDbContext db, ImageUploader images)
    {
        _db = db;
        _images = images;
    }

    /// <summary>Əsas kateqoriya, dərhal ardınca onun alt kateqoriyaları.</summary>
    public async Task<IReadOnlyList<CategoryRow>> GetTreeAsync(CancellationToken cancellationToken)
    {
        var rows = await _db.Categories.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryRow(c.Id, c.Name, c.Slug, c.ImageUrl, c.ParentCategoryId, c.DisplayOrder, c.IsActive, c.Products.Count(p => !p.IsDeleted)))
            .ToListAsync(cancellationToken);
        var children = rows.ToLookup(c => c.ParentId);
        return children[null].SelectMany(c => children[c.Id].Prepend(c)).ToList();
    }

    public async Task<IReadOnlyList<Option>> GetOptionsAsync(CancellationToken cancellationToken) =>
        (await GetTreeAsync(cancellationToken)).Select(c => new Option(c.Id, c.ParentId == null ? c.Name : "– " + c.Name)).ToList();

    public async Task<CategoryForm?> GetFormAsync(int id, CancellationToken cancellationToken)
    {
        var form = await _db.Categories.Where(c => c.Id == id).Select(c => new CategoryForm
        {
            Id = c.Id, Name = c.Name, Slug = c.Slug, Description = c.Description, ParentCategoryId = c.ParentCategoryId,
            DisplayOrder = c.DisplayOrder, IsActive = c.IsActive
        }).SingleOrDefaultAsync(cancellationToken);
        if (form != null) await FillAsync(form, cancellationToken);
        return form;
    }

    /// <summary>Formanın göndərilməyən hissəsi: seçim siyahısı və hazırkı şəkil.</summary>
    public async Task FillAsync(CategoryForm form, CancellationToken cancellationToken)
    {
        form.Parents = await _db.Categories.Where(c => c.ParentCategoryId == null && c.Id != form.Id)
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).Select(c => new Option(c.Id, c.Name)).ToListAsync(cancellationToken);
        form.ImageUrl = await _db.Categories.Where(c => c.Id == form.Id).Select(c => c.ImageUrl).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<OperationResult> SaveAsync(CategoryForm form, CancellationToken cancellationToken)
    {
        var category = form.Id == 0 ? new Category() : await _db.Categories.FindAsync(new object[] { form.Id }, cancellationToken);
        if (category == null) return OperationResult.Fail("Kateqoriya tapılmadı.");

        if (form.ParentCategoryId is { } parentId)
        {
            if (parentId == form.Id || !await _db.Categories.AnyAsync(c => c.Id == parentId && c.ParentCategoryId == null, cancellationToken))
                return OperationResult.Fail("Yalnız əsas kateqoriya seçmək olar.", nameof(form.ParentCategoryId));
            if (form.Id != 0 && await _db.Categories.AnyAsync(c => c.ParentCategoryId == form.Id, cancellationToken))
                return OperationResult.Fail("Alt kateqoriyası olan kateqoriya başqasının altına keçə bilməz.", nameof(form.ParentCategoryId));
        }

        var name = form.Name!.Trim();
        var (slug, slugResult) = await UniqueSlug.ResolveAsync(form.Slug, name, s => _db.Categories.AnyAsync(c => c.Slug == s && c.Id != form.Id, cancellationToken));
        if (!slugResult.Succeeded) return slugResult;

        StoredImage? uploaded = null;
        if (form.Image != null)
        {
            var (result, saved) = await _images.SaveAsync(new[] { form.Image }, "categories", cancellationToken);
            if (!result.Succeeded) return result with { Field = nameof(form.Image) };
            uploaded = saved[0];
        }

        var oldImage = category.ImagePublicId;
        category.Name = name;
        category.Slug = slug!;
        category.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
        category.ParentCategoryId = form.ParentCategoryId;
        category.DisplayOrder = form.DisplayOrder ?? 0;
        category.IsActive = form.IsActive;
        if (uploaded != null || form.RemoveImage)
        {
            category.ImageUrl = uploaded?.Url;
            category.ImagePublicId = uploaded?.PublicId;
        }
        if (form.Id == 0) _db.Categories.Add(category);

        try
        {
            await _db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            await _images.DeleteAsync(new[] { uploaded?.PublicId });
            if (exception is DbUpdateException update && update.IsUniqueViolation()) return UniqueSlug.Taken;
            throw;
        }
        if (oldImage != category.ImagePublicId) await _images.DeleteAsync(new[] { oldImage });
        return OperationResult.Success;
    }

    public async Task<OperationResult> DeleteAsync(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return OperationResult.Fail("Kateqoriya tapılmadı.");
        _db.Categories.Remove(category);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            return OperationResult.Fail("Məhsulu və ya alt kateqoriyası olan kateqoriya silinmir. Arxivdəki məhsullar da sayılır. Əvəzinə onu gizlədə bilərsiniz.");
        }
        await _images.DeleteAsync(new[] { category.ImagePublicId });
        return OperationResult.Success;
    }
}
