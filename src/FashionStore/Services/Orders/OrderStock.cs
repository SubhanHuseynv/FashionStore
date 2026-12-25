using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Orders;

/// <summary>
/// Sifarişin stoka təsiri. Bütün metodlar çağıranın tranzaksiyasında işləyir.
/// Variantlar həmişə id sırası ilə kilidlənir: iki sifariş bir-birini gözləyib dalana dirənmir.
/// </summary>
internal static class OrderStock
{
    public static async Task<Dictionary<int, ProductVariant>> LockAsync(ApplicationDbContext db, IEnumerable<int> variantIds)
    {
        var ids = variantIds.Distinct().ToArray();
        return await db.ProductVariants.FromSqlInterpolated($"SELECT * FROM \"ProductVariants\" WHERE \"Id\" = ANY ({ids}) ORDER BY \"Id\" FOR UPDATE")
            .ToDictionaryAsync(v => v.Id);
    }

    /// <summary>Stok çatmırsa heç nə dəyişmir və çatmayan sətir qaytarılır.</summary>
    public static async Task<OrderItem?> DeductAsync(ApplicationDbContext db, Order order, StockMovementType type, Guid? userId)
    {
        var variants = await LockAsync(db, order.Items.Select(i => i.ProductVariantId));
        var missing = order.Items.FirstOrDefault(i => variants[i.ProductVariantId].StockQuantity
            < order.Items.Where(x => x.ProductVariantId == i.ProductVariantId).Sum(x => x.Quantity));
        if (missing != null) return missing;
        Move(db, order, variants, type, -1, userId);
        order.IsStockDeducted = true;
        return null;
    }

    public static async Task RestoreAsync(ApplicationDbContext db, Order order, Guid userId)
    {
        if (!order.IsStockDeducted) throw new InvalidOperationException("Bu sifarişin stoku artıq qaytarılıb.");
        Move(db, order, await LockAsync(db, order.Items.Select(i => i.ProductVariantId)), StockMovementType.OrderCancelled, 1, userId);
        order.IsStockDeducted = false;
    }

    private static void Move(ApplicationDbContext db, Order order, Dictionary<int, ProductVariant> variants, StockMovementType type, int sign, Guid? userId)
    {
        foreach (var item in order.Items)
        {
            var variant = variants[item.ProductVariantId];
            variant.StockQuantity += sign * item.Quantity;
            db.StockMovements.Add(new StockMovement
            {
                ProductVariantId = variant.Id, Order = order, Type = type, QuantityChange = sign * item.Quantity,
                StockAfter = variant.StockQuantity, UserId = userId, CreatedAt = DateTime.UtcNow
            });
        }
    }
}
