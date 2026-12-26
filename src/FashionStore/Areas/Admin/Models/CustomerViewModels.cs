using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;

namespace FashionStore.Areas.Admin.Models;

public class CustomerFilter
{
    public const string Active = "aktiv";
    public const string Inactive = "deaktiv";

    public string? Q { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
}

public record CustomerRow(Guid Id, string FullName, string Email, string? PhoneNumber, DateTime CreatedAt, int OrderCount, decimal Spent, bool IsActive, bool IsConfirmed)
{
    public string StatusName => !IsActive ? "Deaktiv" : IsConfirmed ? "Aktiv" : "E-poçt təsdiqlənməyib";
    public string StatusStyle => !IsActive ? "cancelled" : IsConfirmed ? "delivered" : "pending";
}
public record CustomerListViewModel(CustomerFilter Filter, PagedList<CustomerRow> Rows);

public record CustomerOrder(int Id, string OrderNumber, DateTime CreatedAt, OrderStatus Status, decimal TotalAmount);
public record CustomerEvent(string Action, string AdminName, string? Reason, DateTime CreatedAt);

/// <summary>Customer.OrderCount bütün sifarişlər, Spent isə təhvil verilmiş və ödənilmişlərdir.</summary>
public record CustomerDetailsViewModel(CustomerRow Customer, ProfilePageViewModel Profile, PagedList<CustomerOrder> Orders, IReadOnlyList<CustomerEvent> History);

public class CustomerStatusForm
{
    public bool IsActive { get; set; }
    public string? Reason { get; set; }
}
