using FashionStore.Models.Enums;

namespace FashionStore.Services.Orders;

/// <summary>Hansı status dəyişikliyi mümkündür (docs/PLAN.md, "Sifariş statusları"). Enum sırası əsas ardıcıllıqdır.</summary>
public static class OrderStatusRules
{
    /// <summary>Mümkün olmayan dəyişiklik üçün null.</summary>
    public static OrderStatusChangeType? Classify(OrderStatus from, OrderStatus to)
    {
        if (from == to || !Enum.IsDefined(to)) return null;
        if (from == OrderStatus.Cancelled) return to == OrderStatus.Pending ? OrderStatusChangeType.Reopened : null;
        if (to == OrderStatus.Cancelled) return from == OrderStatus.Delivered ? null : OrderStatusChangeType.Cancellation;
        if (to < from) return OrderStatusChangeType.Correction;
        return to == from + 1 ? OrderStatusChangeType.Transition : null;
    }

    public static bool RequiresReason(OrderStatusChangeType type) => type != OrderStatusChangeType.Transition;

    public static OrderStatus? Next(OrderStatus status) => status < OrderStatus.Delivered ? status + 1 : null;

    public static IEnumerable<OrderStatus> Corrections(OrderStatus status) =>
        Enum.GetValues<OrderStatus>().Where(to => Classify(status, to) == OrderStatusChangeType.Correction).Reverse();
}
