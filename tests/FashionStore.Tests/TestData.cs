using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Tests;

internal static class TestData
{
    /// <summary>Verilmiş variantdan bir ədəd alan, tarixçəsi olan qonaq sifarişi.</summary>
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
}
