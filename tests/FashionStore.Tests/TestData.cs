using FashionStore.Services.Email;
using FashionStore.Services.Orders;
using FashionStore.Services.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Tests;

internal static class TestData
{
    /// <summary>Verilmiş variantdan bir ədəd alan, tarixçəsi olan qonaq sifarişi.</summary>
    /// <summary>Xidməti saytsız yoxlayan testlər üçün: məktub növbəyə yazılır, göndərilmir.</summary>
    public static OrderEmails Emails(ApplicationDbContext db) => new(db,
        new EmailQueue(null!, null!, null!, new EphemeralDataProtectionProvider(), NullLogger<EmailQueue>.Instance),
        new StoreContext(null!, NullLogger<StoreContext>.Instance), new ConfigurationBuilder().Build(), NullLogger<OrderEmails>.Instance);

    public static async Task<Order> AddOrderAsync(ApplicationDbContext db, int variantId)
    {
        var variant = await db.ProductVariants.Include(v => v.Product).Include(v => v.Size).Include(v => v.Color).SingleAsync(v => v.Id == variantId);
        var price = variant.Product.Price;
        var order = new Order
        {
            OrderNumber = Guid.NewGuid().ToString("N")[..12], AccessTokenHash = Guid.NewGuid().ToString("N"), CheckoutKey = Guid.NewGuid(),
            FirstName = "Test", LastName = "Alıcı", PhoneNumber = "+994501234567", City = "Bakı", Address = "Test küçəsi 1",
            DeliveryMethodName = "Kuryer", Subtotal = price, DeliveryFee = 5, TotalAmount = price + 5,
            IsStockDeducted = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        order.Items.Add(new OrderItem
        {
            ProductId = variant.ProductId, ProductVariantId = variant.Id, ProductName = variant.Product.Name, Sku = variant.Sku,
            Size = variant.Size.Name, Color = variant.Color.Name, Quantity = 1, UnitPrice = price, TotalPrice = price
        });
        order.StatusHistory.Add(new OrderStatusHistory
        {
            ToStatus = OrderStatus.Pending, ChangeType = OrderStatusChangeType.Created, StockEffect = StockEffect.Deducted,
            ChangedByName = "Qonaq", CreatedAt = DateTime.UtcNow
        });
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    public static async Task<Product> AddAdminProductAsync(ApplicationDbContext db, Category category, Size size, Color color, string slug)
    {
        var product = new Product
        {
            Name = "Admin məhsulu", Slug = slug, Description = "Adminin əlavə etdiyi", Price = 50, Category = category, CreatedAt = DateTime.UtcNow
        };
        product.Variants.Add(new ProductVariant { Size = size, Color = color, Sku = "ADM-" + slug, StockQuantity = 3 });
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product;
    }

    /// <summary>Hər stok dəyəri üçün bir ölçü.</summary>
    public static async Task<(Product Product, int[] Variants)> AddProductAsync(ApplicationDbContext db, decimal price, params int[] stocks)
    {
        var key = Guid.NewGuid().ToString("N")[..10];
        var color = new Color { Name = "Rəng " + key, Slug = key, HexCode = "#000000" };
        var product = new Product
        {
            Name = "Məhsul " + key, Slug = key, Description = "d", Price = price, IsActive = true, CreatedAt = DateTime.UtcNow,
            Category = new Category { Name = "Kateqoriya " + key, Slug = key }
        };
        for (var i = 0; i < stocks.Length; i++)
            product.Variants.Add(new ProductVariant { Color = color, Size = new Size { Name = $"{key}{i}" }, Sku = key + i, StockQuantity = stocks[i] });
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return (product, product.Variants.OrderBy(v => v.Sku).Select(v => v.Id).ToArray());
    }
}
