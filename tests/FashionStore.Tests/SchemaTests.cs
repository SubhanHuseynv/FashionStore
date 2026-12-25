using FashionStore.Data;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FashionStore.Tests;

public class SchemaTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public SchemaTests(DatabaseFixture database) => _database = database;

    private static async Task<int> AddVariantAsync(ApplicationDbContext db)
    {
        var id = Guid.NewGuid().ToString("N")[..10];
        var product = await TestData.AddAdminProductAsync(db, new Category { Name = id, Slug = id }, new Size { Name = id },
            new Color { Name = id, Slug = id, HexCode = "#000000" }, id);
        return product.Variants.Single().Id;
    }

    [DatabaseFact]
    public async Task Migrations_match_the_model()
    {
        await using var db = _database.CreateContext();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [DatabaseFact]
    public async Task Order_history_and_audit_log_cannot_be_changed_or_deleted()
    {
        await using var db = _database.CreateContext();
        var order = await TestData.AddOrderAsync(db, await AddVariantAsync(db));
        db.AuditLogs.Add(new AuditLog { Action = "Test", EntityType = "Order", EntityId = "1", UserName = "test", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        foreach (var sql in new[]
        {
            "UPDATE \"OrderStatusHistory\" SET \"Reason\" = 'x'", "DELETE FROM \"OrderStatusHistory\"", "TRUNCATE \"OrderStatusHistory\"",
            "UPDATE \"AuditLogs\" SET \"Action\" = 'x'", "DELETE FROM \"AuditLogs\"", "TRUNCATE \"AuditLogs\""
        })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Contains("append-only", error.MessageText);
        }

        // Tarixçəsi olan sifarişin özü də silinə bilmir
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Orders\" WHERE \"Id\" = {order.Id}"));
    }

    [DatabaseFact]
    public async Task Correction_without_reason_is_rejected()
    {
        await using var db = _database.CreateContext();
        var order = await TestData.AddOrderAsync(db, await AddVariantAsync(db));
        OrderStatusHistory Correction(string? reason) => new()
        {
            OrderId = order.Id, FromStatus = OrderStatus.Shipped, ToStatus = OrderStatus.Processing, ChangeType = OrderStatusChangeType.Correction,
            ChangedByName = "Admin", Reason = reason, CreatedAt = DateTime.UtcNow
        };

        db.OrderStatusHistory.Add(Correction("  "));
        await AssertRejectedAsync(db, "CK_OrderStatusHistory_Reason");

        db.ChangeTracker.Clear();
        db.OrderStatusHistory.Add(Correction("Səhvən göndərilmiş kimi qeyd olunub"));
        await db.SaveChangesAsync();
    }

    [DatabaseFact]
    public async Task Stock_and_order_invariants_are_enforced()
    {
        await using var db = _database.CreateContext();
        var variantId = await AddVariantAsync(db);
        var order = await TestData.AddOrderAsync(db, variantId);

        (await db.ProductVariants.SingleAsync(v => v.Id == variantId)).StockQuantity = -1;
        await AssertRejectedAsync(db, "CK_ProductVariants_Stock");
        db.ChangeTracker.Clear();

        // Ləğv olunmuş sifariş stokdan yenidən çıxılmadan aktivləşdirilə bilməz
        var cancelled = await db.Orders.SingleAsync(o => o.Id == order.Id);
        cancelled.Status = OrderStatus.Cancelled;
        cancelled.IsStockDeducted = false;
        await db.SaveChangesAsync();
        cancelled.Status = OrderStatus.Pending;
        await AssertRejectedAsync(db, "CK_Orders_ActiveHasStock");
        db.ChangeTracker.Clear();

        (await db.Orders.SingleAsync(o => o.Id == order.Id)).TotalAmount += 1;
        await AssertRejectedAsync(db, "CK_Orders_Amounts");
    }

    [DatabaseFact]
    public async Task Two_admins_cannot_overwrite_each_others_order_change()
    {
        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        var id = (await TestData.AddOrderAsync(first, await AddVariantAsync(first))).Id;
        first.ChangeTracker.Clear();

        var a = await first.Orders.SingleAsync(o => o.Id == id);
        var b = await second.Orders.SingleAsync(o => o.Id == id);
        a.Status = OrderStatus.Confirmed;
        b.Status = OrderStatus.Processing;
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [DatabaseFact]
    public async Task Base_data_is_created_once_and_keeps_admin_changes()
    {
        await using var db = _database.CreateContext();
        await new BaseDataSeeder(db).RunAsync();
        var baku = await db.DeliveryMethods.SingleAsync(m => m.Price == 5);
        baku.Price = 6;
        await db.SaveChangesAsync();
        await new BaseDataSeeder(db).RunAsync();

        Assert.Equal(new[] { 6m, 7m }, await db.DeliveryMethods.OrderBy(m => m.DisplayOrder).Select(m => m.Price).ToArrayAsync());
        Assert.Equal(32, await db.DeliveryCities.CountAsync());
        Assert.Equal("Kuryer, Bakı", (await db.DeliveryCities.Include(c => c.DeliveryMethod).SingleAsync(c => c.Name == "Sumqayıt")).DeliveryMethod.Name);
        Assert.Equal(1, await db.StoreSettings.CountAsync());
    }

    private static async Task AssertRejectedAsync(ApplicationDbContext db, string constraint)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(constraint, Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }
}
