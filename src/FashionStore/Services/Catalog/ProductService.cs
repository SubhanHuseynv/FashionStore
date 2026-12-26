using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

/// <summary>Məhsulların və variantların admin əməliyyatları.</summary>
public class ProductService
{
    private const int PageSize = 20;
    private const string Xmin = "xmin";
    private const string NotFound = "Məhsul tapılmadı.";
    private static readonly JsonSerializerOptions AuditJson = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    private readonly ApplicationDbContext _db;
    private readonly CategoryService _categories;
    private readonly ImageUploader _images;

    public ProductService(ApplicationDbContext db, CategoryService categories, ImageUploader images)
    {
        _db = db;
        _categories = categories;
        _images = images;
    }

    public async Task<ProductListViewModel> GetListAsync(ProductFilter filter, CancellationToken cancellationToken)
    {
        var query = _db.Products.Where(p => p.IsDeleted == (filter.Status == ProductFilter.Archived));
        if (filter.Status == ProductFilter.Visible) query = query.Where(p => p.IsActive);
        if (filter.Status == ProductFilter.Hidden) query = query.Where(p => !p.IsActive);
        if (filter.Gender is { } gender) query = query.Where(p => p.Gender == gender);
        if (filter.Category is { } category) query = query.Where(p => p.CategoryId == category || p.Category.ParentCategoryId == category);
        if (SearchPattern.Create(filter.Q) is { } text)
        {
            var sku = SearchPattern.CreateRaw(filter.Q!);
            query = query.Where(p => EF.Functions.Like(p.SearchText, text, SearchPattern.Escape)
                || p.Variants.Any(v => EF.Functions.ILike(v.Sku, sku, SearchPattern.Escape)));
        }
        var rows = query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Select(p => new ProductRow(p.Id, p.Name, p.Images.Where(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault(), p.Category.Name, p.Gender,
                p.Price, p.OldPrice, p.Variants.Where(v => v.IsActive).Sum(v => v.StockQuantity), p.IsActive, p.IsDeleted));
        return new ProductListViewModel(filter, await _categories.GetOptionsAsync(cancellationToken),
            await PagedList<ProductRow>.CreateAsync(rows, filter.Page, PageSize, cancellationToken));
    }

    public async Task<ProductEditViewModel?> GetAsync(int id, CancellationToken cancellationToken)
    {
        var product = await _db.Products.Where(p => p.Id == id).Select(p => new
        {
            p.IsDeleted,
            HasOrders = _db.OrderItems.Any(i => i.ProductId == p.Id),
            Form = new ProductForm
            {
                Id = p.Id, Name = p.Name, Slug = p.Slug, Description = p.Description, Price = p.Price, OldPrice = p.OldPrice, CategoryId = p.CategoryId,
                Gender = p.Gender, IsNew = p.IsNew, IsFeatured = p.IsFeatured, IsActive = p.IsActive, Version = EF.Property<uint>(p, Xmin)
            }
        }).SingleOrDefaultAsync(cancellationToken);
        if (product == null) return null;

        product.Form.Categories = await _categories.GetOptionsAsync(cancellationToken);
        return new ProductEditViewModel
        {
            Form = product.Form,
            Name = product.Form.Name!,
            IsDeleted = product.IsDeleted,
            HasOrders = product.HasOrders,
            Images = await _db.ProductImages.Where(i => i.ProductId == id).OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                .Select(i => new ProductImageRow(i.Id, i.ImageUrl, i.AltText, i.IsMain)).ToListAsync(cancellationToken),
            Variants = await _db.ProductVariants.Where(v => v.ProductId == id)
                .OrderBy(v => v.Color.DisplayOrder).ThenBy(v => v.ColorId).ThenBy(v => v.Size.DisplayOrder).ThenBy(v => v.SizeId)
                .Select(v => new VariantRow(v.Id, v.Color.Name, v.Color.HexCode, v.Size.Name, v.Sku, v.StockQuantity, v.IsActive)).ToListAsync(cancellationToken),
            Colors = await _db.Colors.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).Select(c => new Option(c.Id, c.Name)).ToListAsync(cancellationToken),
            Sizes = await _db.Sizes.OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name).Select(s => new Option(s.Id, s.Name)).ToListAsync(cancellationToken)
        };
    }

    /// <summary>Yeni məhsul gizli yaranır: şəkil və variant əlavə olunandan sonra satışa çıxarılır.</summary>
    public async Task<(OperationResult Result, int Id)> CreateAsync(ProductForm form, CancellationToken cancellationToken)
    {
        var product = new Product { IsActive = false, CreatedAt = DateTime.UtcNow };
        _db.Products.Add(product);
        var result = await ApplyAsync(product, form, cancellationToken);
        return (result.Succeeded ? await SaveAsync() : result, product.Id);
    }

    public async Task<OperationResult> UpdateAsync(ProductForm form, Guid adminId, CancellationToken cancellationToken)
    {
        var product = await _db.Products.SingleOrDefaultAsync(p => p.Id == form.Id, cancellationToken);
        if (product == null) return OperationResult.Fail(NotFound);
        if (product.IsDeleted) return OperationResult.Fail("Məhsul arxivdədir. Əvvəl onu bərpa edin.");
        if (form.IsActive && !product.IsActive)
        {
            if (!await _db.ProductImages.AnyAsync(i => i.ProductId == form.Id, cancellationToken))
                return OperationResult.Fail("Satışa çıxarmaq üçün ən azı bir şəkil əlavə edin.", nameof(form.IsActive));
            if (!await _db.ProductVariants.AnyAsync(v => v.ProductId == form.Id && v.IsActive, cancellationToken))
                return OperationResult.Fail("Satışa çıxarmaq üçün ən azı bir aktiv variant əlavə edin.", nameof(form.IsActive));
        }
        var result = await ApplyAsync(product, form, cancellationToken);
        if (!result.Succeeded) return result;
        product.IsActive = form.IsActive;
        var prices = _db.Changes(product).Where(c => c.Key is nameof(Product.Price) or nameof(Product.OldPrice)).ToDictionary(c => c.Key, c => c.Value);
        if (prices.Count > 0) await _db.AddAuditAsync(adminId, "ProductPriceChanged", nameof(Product), product.Id, prices);
        _db.Entry(product).Property<uint>(Xmin).OriginalValue = form.Version;
        return await SaveAsync();
    }

    private async Task<OperationResult> ApplyAsync(Product product, ProductForm form, CancellationToken cancellationToken)
    {
        if (!await _db.Categories.AnyAsync(c => c.Id == form.CategoryId, cancellationToken)) return OperationResult.Fail("Kateqoriya seçin.", nameof(form.CategoryId));
        var name = form.Name!.Trim();
        var (slug, result) = await UniqueSlug.ResolveAsync(form.Slug, name, s => _db.Products.AnyAsync(p => p.Slug == s && p.Id != form.Id, cancellationToken));
        if (!result.Succeeded) return result;

        product.Name = name;
        product.Slug = slug!;
        product.Description = form.Description!.Trim();
        product.Price = form.Price!.Value;
        product.OldPrice = form.OldPrice;
        product.CategoryId = form.CategoryId!.Value;
        product.Gender = form.Gender!.Value;
        product.IsNew = form.IsNew;
        product.IsFeatured = form.IsFeatured;
        return OperationResult.Success;
    }

    private async Task<OperationResult> SaveAsync()
    {
        try
        {
            await _db.SaveChangesAsync();
            return OperationResult.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Fail("Bu məhsulu siz formanı açandan sonra başqası dəyişib. Səhifəni yeniləyib dəyişikliyi təkrar edin.");
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return UniqueSlug.Taken;
        }
    }

    /// <summary>Arxivlənmiş məhsul mağazada görünmür, sifariş tarixçəsi isə qalır. Bərpa olunan məhsul əvvəlcə gizli olur.</summary>
    public async Task<OperationResult> SetArchivedAsync(int id, bool archived)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return OperationResult.Fail(NotFound);
        product.IsDeleted = archived;
        product.IsActive = false;
        return await SaveAsync();
    }

    /// <summary>Yalnız arxivdəki və heç vaxt sifariş olunmamış məhsul üçün. Audit jurnalında iz qalır.</summary>
    public async Task<OperationResult> DeletePermanentlyAsync(int id, Guid userId, string userName)
    {
        var product = await _db.Products.Include(p => p.Images).Include(p => p.Variants).SingleOrDefaultAsync(p => p.Id == id);
        if (product == null) return OperationResult.Fail(NotFound);
        if (!product.IsDeleted) return OperationResult.Fail("Əvvəl məhsulu arxivləyin.");

        var files = product.Images.Select(i => i.PublicId).ToList();
        _db.AuditLogs.Add(new AuditLog
        {
            Action = "ProductDeleted", EntityType = nameof(Product), EntityId = id.ToString(), UserId = userId, UserName = userName, CreatedAt = DateTime.UtcNow,
            Details = JsonSerializer.Serialize(new { product.Name, product.Slug, product.Price, Variants = product.Variants.Count }, AuditJson)
        });
        _db.Products.Remove(product);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            return OperationResult.Fail("Sifarişi olan məhsul silinmir, arxivdə qalır.");
        }
        await _images.DeleteAsync(files);
        return OperationResult.Success;
    }

    /// <summary>Artıq mövcud olan rəng və ölçü cütü ötürülür.</summary>
    public async Task<(OperationResult Result, int Added)> AddVariantsAsync(int productId, NewVariantsForm form, Guid userId)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == productId)) return (OperationResult.Fail(NotFound), 0);
        var color = await _db.Colors.FindAsync(form.ColorId!.Value);
        if (color == null) return (OperationResult.Fail("Rəng seçin."), 0);
        var existing = await _db.ProductVariants.Where(v => v.ProductId == productId && v.ColorId == color.Id).Select(v => v.SizeId).ToListAsync();
        var sizes = await _db.Sizes.Where(s => form.SizeIds.Contains(s.Id) && !existing.Contains(s.Id)).ToListAsync();
        if (sizes.Count == 0) return (OperationResult.Fail("Seçilmiş ölçülər bu rəngdə artıq var."), 0);

        var now = DateTime.UtcNow;
        var stock = form.StockQuantity!.Value;
        foreach (var size in sizes)
        {
            var variant = new ProductVariant
            {
                ProductId = productId, ColorId = color.Id, SizeId = size.Id, StockQuantity = stock,
                Sku = $"P{productId:0000}-{color.Slug}-{SlugHelper.Create(size.Name)}".ToUpperInvariant()
            };
            _db.ProductVariants.Add(variant);
            if (stock > 0)
                _db.StockMovements.Add(new StockMovement
                {
                    ProductVariant = variant, Type = StockMovementType.Initial, QuantityChange = stock, StockAfter = stock, UserId = userId, CreatedAt = now
                });
        }
        try
        {
            await _db.SaveChangesAsync();
            return (OperationResult.Success, sizes.Count);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return (OperationResult.Fail("Bu variant və ya onun SKU kodu artıq var. Səhifəni yeniləyib yoxlayın."), 0);
        }
    }

    public async Task<OperationResult> UpdateVariantAsync(int productId, int variantId, VariantForm form)
    {
        var variant = await _db.ProductVariants.SingleOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId);
        if (variant == null) return OperationResult.Fail("Variant tapılmadı.");
        variant.Sku = form.Sku!.Trim().ToUpperInvariant();
        variant.IsActive = form.IsActive;
        try
        {
            await _db.SaveChangesAsync();
            return OperationResult.Success;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return OperationResult.Fail("Bu SKU başqa variantda istifadə olunur.");
        }
    }

    public async Task<OperationResult> DeleteVariantAsync(int productId, int variantId)
    {
        var variant = await _db.ProductVariants.SingleOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId);
        if (variant == null) return OperationResult.Fail("Variant tapılmadı.");
        _db.ProductVariants.Remove(variant);
        try
        {
            await _db.SaveChangesAsync();
            return OperationResult.Success;
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            return OperationResult.Fail("Sifarişi olan variant silinmir. Əvəzinə onu satışdan çıxarın.");
        }
    }
}
