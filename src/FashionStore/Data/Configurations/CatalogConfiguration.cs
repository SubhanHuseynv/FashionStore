using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FashionStore.Data.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.Property(c => c.Slug).HasMaxLength(120);
        builder.Property(c => c.Description).HasMaxLength(1000);
        builder.Property(c => c.SeedKey).HasMaxLength(60);
        builder.HasIndex(c => c.Slug).IsUnique();
        builder.HasIndex(c => c.SeedKey).IsUnique();
        builder.HasOne(c => c.ParentCategory).WithMany(c => c.SubCategories)
            .HasForeignKey(c => c.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_Categories_NotOwnParent", "\"ParentCategoryId\" <> \"Id\""));
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.Property(p => p.Slug).HasMaxLength(220);
        builder.Property(p => p.Description).HasMaxLength(4000);
        builder.Property(p => p.SearchText).HasMaxLength(4300);
        builder.Property(p => p.SeedKey).HasMaxLength(60);
        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasIndex(p => p.SeedKey).IsUnique();
        // Mağaza siyahısı: aktiv məhsullar, cins üzrə, yenidən köhnəyə
        builder.HasIndex(p => new { p.IsActive, p.IsDeleted, p.Gender, p.CreatedAt });
        builder.HasIndex(p => p.Price);
        builder.HasIndex(p => p.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasOne(p => p.Category).WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<uint>("xmin").IsRowVersion();
        builder.ToTable(t => t.HasCheckConstraint("CK_Products_Price", "\"Price\" > 0"));
        builder.ToTable(t => t.HasCheckConstraint("CK_Products_OldPrice", "\"OldPrice\" > \"Price\""));
    }
}

public class SizeConfiguration : IEntityTypeConfiguration<Size>
{
    public void Configure(EntityTypeBuilder<Size> builder)
    {
        builder.Property(s => s.Name).HasMaxLength(20);
        builder.Property(s => s.SeedKey).HasMaxLength(60);
        builder.HasIndex(s => s.Name).IsUnique();
        builder.HasIndex(s => s.SeedKey).IsUnique();
    }
}

public class ColorConfiguration : IEntityTypeConfiguration<Color>
{
    public void Configure(EntityTypeBuilder<Color> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(50);
        builder.Property(c => c.Slug).HasMaxLength(60);
        builder.Property(c => c.HexCode).HasMaxLength(7);
        builder.Property(c => c.SeedKey).HasMaxLength(60);
        builder.HasIndex(c => c.Slug).IsUnique();
        builder.HasIndex(c => c.SeedKey).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("CK_Colors_HexCode", "\"HexCode\" ~ '^#[0-9a-fA-F]{6}$'"));
    }
}

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.Property(v => v.Sku).HasMaxLength(60);
        builder.HasIndex(v => v.Sku).IsUnique();
        builder.HasIndex(v => new { v.ProductId, v.SizeId, v.ColorId }).IsUnique();
        builder.HasOne(v => v.Product).WithMany(p => p.Variants).HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.Size).WithMany().HasForeignKey(v => v.SizeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Color).WithMany().HasForeignKey(v => v.ColorId).OnDelete(DeleteBehavior.Restrict);
        // Son müdafiə xətti: servisdə səhv olsa belə stok mənfiyə düşə bilməz
        builder.ToTable(t => t.HasCheckConstraint("CK_ProductVariants_Stock", "\"StockQuantity\" >= 0"));
    }
}

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.HasOne(i => i.Product).WithMany(p => p.Images).HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(i => new { i.ProductId, i.DisplayOrder });
        builder.HasIndex(i => i.ProductId).IsUnique().HasFilter("\"IsMain\"").HasDatabaseName("IX_ProductImages_OneMainPerProduct");
    }
}

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.HasIndex(m => new { m.ProductVariantId, m.CreatedAt });
        // Satılmış variant OrderItem-ə görə silinə bilmir, ona görə cascade yalnız satışı olmayanlara aiddir
        builder.HasOne(m => m.ProductVariant).WithMany().HasForeignKey(m => m.ProductVariantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(m => m.Order).WithMany().HasForeignKey(m => m.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_StockMovements_StockAfter", "\"StockAfter\" >= 0"));
        builder.ToTable(t => t.HasCheckConstraint("CK_StockMovements_Change", "\"QuantityChange\" <> 0"));
    }
}
