using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FashionStore.Areas.Admin.Models;

public record Option(int Id, string Name);

public class ProductFilter
{
    public const string Visible = "satisda";
    public const string Hidden = "gizli";
    public const string Archived = "arxiv";

    public string? Q { get; set; }
    public int? Category { get; set; }
    public Gender? Gender { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
}

public record ProductListViewModel(ProductFilter Filter, IReadOnlyList<Option> Categories, PagedList<ProductRow> Rows);
public record ProductRow(int Id, string Name, string? ImageUrl, string Category, Gender Gender, decimal Price, decimal? OldPrice, int Stock, bool IsActive, bool IsDeleted);

public class ProductForm
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Slug { get; set; }
    public string? Description { get; set; }
    public decimal? Price { get; set; }
    public decimal? OldPrice { get; set; }
    public int? CategoryId { get; set; }
    public Gender? Gender { get; set; }
    public bool IsNew { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Formanın açıldığı andakı versiya: başqa adminin dəyişikliyi səssizcə silinmir.</summary>
    public uint Version { get; set; }

    [BindNever] public IReadOnlyList<Option> Categories { get; set; } = Array.Empty<Option>();
}

public class ProductEditViewModel
{
    public ProductForm Form { get; set; } = null!;
    public string Name { get; init; } = "";
    public bool IsDeleted { get; init; }
    public bool HasOrders { get; init; }
    public IReadOnlyList<ProductImageRow> Images { get; init; } = Array.Empty<ProductImageRow>();
    public IReadOnlyList<VariantRow> Variants { get; init; } = Array.Empty<VariantRow>();
    public IReadOnlyList<Option> Colors { get; init; } = Array.Empty<Option>();
    public IReadOnlyList<Option> Sizes { get; init; } = Array.Empty<Option>();
}

public record ProductImageRow(int Id, string Url, string? AltText, bool IsMain);
public record VariantRow(int Id, string Color, string ColorHex, string Size, string Sku, int StockQuantity, bool IsActive);

public class ProductImageForm
{
    public string? AltText { get; set; }
    public IFormFile? File { get; set; }
}

/// <summary>Bir rəng və bir neçə ölçü üçün variantlar birdən yaradılır.</summary>
public class NewVariantsForm
{
    public int? ColorId { get; set; }
    public List<int> SizeIds { get; set; } = new();
    public int? StockQuantity { get; set; }
}

public class VariantForm
{
    public string? Sku { get; set; }
    public bool IsActive { get; set; }
}

public record CategoryRow(int Id, string Name, string Slug, string? ImageUrl, int? ParentId, int DisplayOrder, bool IsActive, int ProductCount);

public class CategoryForm
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Slug { get; set; }
    public string? Description { get; set; }
    public int? ParentCategoryId { get; set; }
    public int? DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public IFormFile? Image { get; set; }
    public bool RemoveImage { get; set; }

    [BindNever] public string? ImageUrl { get; set; }
    [BindNever] public IReadOnlyList<Option> Parents { get; set; } = Array.Empty<Option>();
}

public record AttributesViewModel(IReadOnlyList<ColorRow> Colors, IReadOnlyList<SizeRow> Sizes);
public record ColorRow(int Id, string Name, string HexCode, int DisplayOrder, bool IsUsed);
public record SizeRow(int Id, string Name, int DisplayOrder, bool IsUsed);

public class ColorForm
{
    public string? Name { get; set; }
    public string? HexCode { get; set; }
    public int? DisplayOrder { get; set; }
}

public class SizeForm
{
    public string? Name { get; set; }
    public int? DisplayOrder { get; set; }
}
