using FashionStore.Models.Enums;

namespace FashionStore.Areas.Admin.Models;

public class DashboardViewModel
{
    public ReportPeriod Period { get; init; } = null!;
    public string Currency { get; init; } = "";

    // Seçilmiş dövr
    public decimal Revenue { get; init; }
    public int OrderCount { get; init; }
    public int DeliveredCount { get; init; }
    public int CancelledCount { get; init; }
    public BarChart RevenueChart { get; init; } = null!;
    public BarChart OrdersChart { get; init; } = null!;
    public IReadOnlyList<BestSellerRow> BestSellers { get; init; } = Array.Empty<BestSellerRow>();

    // Hazırkı vəziyyət
    public int PendingCount { get; init; }
    public int PendingReviewCount { get; init; }
    public int ActiveProductCount { get; init; }
    public int CustomerCount { get; init; }
    public int LowStockThreshold { get; init; }
    public int LowStockCount { get; init; }
    public int OutOfStockCount { get; init; }
    public IReadOnlyList<RecentOrderRow> RecentOrders { get; init; } = Array.Empty<RecentOrderRow>();
    public IReadOnlyList<LowStockRow> LowStock { get; init; } = Array.Empty<LowStockRow>();
}

public record BestSellerRow(string Name, int Quantity, decimal Amount);
public record RecentOrderRow(int Id, string OrderNumber, string CustomerName, bool IsGuest, DateTime CreatedAt, decimal TotalAmount, OrderStatus Status);
public record LowStockRow(int VariantId, string ProductName, string Size, string Color, string Sku, int StockQuantity);
