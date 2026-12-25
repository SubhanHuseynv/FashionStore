using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;

namespace FashionStore.Areas.Admin.Models;

public class OrderFilter
{
    public const string Guest = "qonaq";
    public const string Registered = "hesab";

    public string? Q { get; set; }
    public OrderStatus? Status { get; set; }
    public string? Customer { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Page { get; set; } = 1;
}

/// <summary>Version admin səhifəni açandakı vəziyyətdir: arada başqası dəyişibsə, əməliyyat rədd olunur.</summary>
public class OrderStatusForm
{
    public OrderStatus? Target { get; set; }
    public string? Reason { get; set; }
    public bool GoodsReturned { get; set; }
    public uint Version { get; set; }
}

public class OrderReturnForm
{
    public string? Reason { get; set; }
    public uint Version { get; set; }
}

public record OrderRow(int Id, string OrderNumber, string CustomerName, bool IsGuest, string PhoneNumber, string City, DateTime CreatedAt,
    int ItemCount, decimal TotalAmount, OrderStatus Status, PaymentStatus PaymentStatus);
public record OrderListViewModel(OrderFilter Filter, PagedList<OrderRow> Rows, IReadOnlyDictionary<OrderStatus, int> Counts);
public record OrderDetailsViewModel(Order Order, string? AccountEmail, uint Version);
