using FashionStore.Models.Enums;

namespace FashionStore.Models.Entities;

public class Category : ISeedOwned
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Slug { get; set; } = null!;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public string? ImagePublicId { get; set; }
    public int? ParentCategoryId { get; set; }
    public Category? ParentCategory { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public string? SeedKey { get; set; }

    public List<Category> SubCategories { get; } = new();
    public List<Product> Products { get; } = new();
}

public class Product : ISeedOwned
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Slug { get; set; } = null!;
    public string Description { get; set; } = null!;

    /// <summary>Hazırkı satış qiyməti.</summary>
    public decimal Price { get; set; }
    /// <summary>Doludursa məhsul endirimdədir və həmişə <see cref="Price"/>-dan böyükdür.</summary>
    public decimal? OldPrice { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public Gender Gender { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsNew { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Sifarişi olan məhsul bazadan silinmir, arxivlənir.</summary>
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Axtarış üçün sadələşdirilmiş mətn ("köynək" -> "koynek"). ApplicationDbContext doldurur.</summary>
    public string SearchText { get; private set; } = "";
    public string? SeedKey { get; set; }

    public List<ProductVariant> Variants { get; } = new();
    public List<ProductImage> Images { get; } = new();

    internal void RefreshSearchText() => SearchText = Extensions.SlugHelper.Normalize($"{Name} {Description}");
}

public class Size : ISeedOwned
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int DisplayOrder { get; set; }
    public string? SeedKey { get; set; }
}

public class Color : ISeedOwned
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Slug { get; set; } = null!;
    /// <summary>#rrggbb</summary>
    public string HexCode { get; set; } = null!;
    public int DisplayOrder { get; set; }
    public string? SeedKey { get; set; }
}

public class ProductVariant
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int SizeId { get; set; }
    public Size Size { get; set; } = null!;
    public int ColorId { get; set; }
    public Color Color { get; set; } = null!;
    public string Sku { get; set; } = null!;
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ProductImage
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string ImageUrl { get; set; } = null!;
    /// <summary>Cloudinary identifikatoru; xarici demo şəkillərdə boşdur.</summary>
    public string? PublicId { get; set; }
    public string? AltText { get; set; }
    public bool IsMain { get; set; }
    public int DisplayOrder { get; set; }
}

/// <summary>Stokun hər dəyişikliyi. Tətbiq bu sətirləri dəyişmir; yalnız heç vaxt satılmamış variant tam silinəndə onunla gedir.</summary>
public class StockMovement
{
    public long Id { get; set; }
    public int ProductVariantId { get; set; }
    public ProductVariant ProductVariant { get; set; } = null!;
    public StockMovementType Type { get; set; }
    public int QuantityChange { get; set; }
    public int StockAfter { get; set; }
    public int? OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}
