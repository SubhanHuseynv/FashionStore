using System.Text.Json;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Orders;

/// <summary>
/// Sifarişin statusunu dəyişən yeganə yer. Status, ödəniş, stok, tarixçə və audit bir tranzaksiyadadır:
/// ya hamısı yazılır, ya heç biri. Tarixçəni silən və ya dəyişən metod yoxdur, baza trigger-i də buna icazə vermir.
/// </summary>
public class OrderStatusService
{
    private const string ChangedMeanwhile = "Bu sifarişi başqa admin dəyişib. Yeni vəziyyətə baxıb yenidən cəhd edin.";

    private readonly ApplicationDbContext _db;

    private readonly OrderEmails _emails;

    public OrderStatusService(ApplicationDbContext db, OrderEmails emails)
    {
        _db = db;
        _emails = emails;
    }

    public Task<OperationResult> ChangeAsync(int orderId, OrderStatusForm form, Guid adminId) => RunAsync(orderId, form.Version, adminId, async (order, admin) =>
    {
        var from = order.Status;
        var to = form.Target!.Value;
        if (OrderStatusRules.Classify(from, to) is not { } type) return OperationResult.Fail($"\"{from.Name()}\" statusundan \"{to.Name()}\" statusuna keçmək olmaz.");
        var reason = Clean(form.Reason);
        if (reason == null && OrderStatusRules.RequiresReason(type)) return OperationResult.Fail("Səbəbi yazın.", nameof(OrderStatusForm.Reason));

        var stock = StockEffect.None;
        if (type == OrderStatusChangeType.Cancellation && order.IsStockDeducted && (from != OrderStatus.Shipped || form.GoodsReturned))
        {
            await OrderStock.RestoreAsync(_db, order, adminId);
            stock = StockEffect.Restored;
        }
        // Göndərilib ləğv olunmuş, amma malı qayıtmamış sifarişdə stok hələ çıxılmış sayılır: ikinci dəfə çıxılmır
        else if (type == OrderStatusChangeType.Reopened && !order.IsStockDeducted)
        {
            if (await OrderStock.DeductAsync(_db, order, StockMovementType.OrderReopened, adminId) is { } missing)
                return OperationResult.Fail($"Bərpa olunmadı: \"{missing.ProductName}\" ({missing.Color}, {missing.Size}) stokda çatmır.");
            stock = StockEffect.Deducted;
        }

        var payment = order.PaymentStatus;
        order.Status = to;
        if (to == OrderStatus.Delivered) order.PaymentStatus = PaymentStatus.Paid; // qapıda nağd ödəniş təhvil anında alınır
        else if (from == OrderStatus.Delivered && payment == PaymentStatus.Paid) order.PaymentStatus = PaymentStatus.Pending;

        var isCritical = type is OrderStatusChangeType.Correction or OrderStatusChangeType.Reopened || (type == OrderStatusChangeType.Cancellation && from == OrderStatus.Shipped);
        Record(order, admin, type, from, payment, stock, reason, isCritical ? "OrderStatus" + type : null);
        _emails.AddStatusChanged(order);
        return OperationResult.Success;
    });

    /// <summary>Göndəriləndən sonra ləğv olunmuş sifarişin malı anbara çatanda stok bir dəfə qaytarılır.</summary>
    public Task<OperationResult> ConfirmReturnAsync(int orderId, OrderReturnForm form, Guid adminId) => RunAsync(orderId, form.Version, adminId, async (order, admin) =>
    {
        if (order.Status != OrderStatus.Cancelled || !order.IsStockDeducted) return OperationResult.Fail("Bu sifariş üçün qaytarılmalı mal yoxdur.");
        if (Clean(form.Reason) is not { } reason) return OperationResult.Fail("Qeyd yazın.", nameof(OrderReturnForm.Reason));
        await OrderStock.RestoreAsync(_db, order, adminId);
        Record(order, admin, OrderStatusChangeType.Correction, order.Status, order.PaymentStatus, StockEffect.Restored, reason, "OrderGoodsReturned");
        return OperationResult.Success;
    });

    private async Task<OperationResult> RunAsync(int orderId, uint version, Guid adminId, Func<Order, ApplicationUser, Task<OperationResult>> change)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var order = (await _db.Orders.FromSqlInterpolated($"SELECT *, xmin FROM \"Orders\" WHERE \"Id\" = {orderId} FOR UPDATE").ToListAsync()).SingleOrDefault();
        if (order == null) return OperationResult.Fail("Sifariş tapılmadı.");
        if (_db.Entry(order).Property<uint>("xmin").CurrentValue != version) return OperationResult.Fail(ChangedMeanwhile);
        await _db.Entry(order).Collection(o => o.Items).LoadAsync();

        var result = await change(order, await _db.Users.SingleAsync(u => u.Id == adminId));
        if (!result.Succeeded)
        {
            _db.ChangeTracker.Clear();
            return result;
        }
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        _emails.Wake();
        return result;
    }

    private void Record(Order order, ApplicationUser admin, OrderStatusChangeType type, OrderStatus from, PaymentStatus fromPayment, StockEffect stock, string? reason, string? auditAction)
    {
        var now = DateTime.UtcNow;
        _db.OrderStatusHistory.Add(new OrderStatusHistory
        {
            Order = order, FromStatus = from, ToStatus = order.Status, ChangeType = type, FromPaymentStatus = fromPayment, ToPaymentStatus = order.PaymentStatus,
            StockEffect = stock, ChangedByUserId = admin.Id, ChangedByName = admin.FullName, Reason = reason, CreatedAt = now
        });
        if (auditAction == null) return;
        _db.AuditLogs.Add(new AuditLog
        {
            Action = auditAction, EntityType = nameof(Order), EntityId = order.Id.ToString(), UserId = admin.Id, UserName = admin.FullName, Reason = reason, CreatedAt = now,
            Details = JsonSerializer.Serialize(new
            {
                order.OrderNumber, From = from.ToString(), To = order.Status.ToString(),
                PaymentFrom = fromPayment.ToString(), PaymentTo = order.PaymentStatus.ToString(), Stock = stock.ToString()
            })
        });
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
