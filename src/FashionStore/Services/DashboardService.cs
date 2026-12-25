using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services;

/// <summary>
/// Dövr sifarişin verildiyi tarixə görədir. Gəlir yalnız təhvil verilmiş və ödənilmiş sifarişlərin cəmidir (çatdırılma daxil).
/// </summary>
public class DashboardService
{
    private const int ListSize = 8;
    private const int DailyChartMaxDays = 92;

    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db) => _db = db;

    public async Task<DashboardViewModel> GetAsync(ReportPeriod period, CancellationToken cancellationToken)
    {
        var settings = await _db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? new StoreSettings();
        var fromUtc = StoreClock.ToUtc(period.From);
        var toUtc = StoreClock.ToUtc(period.To.AddDays(1));
        var orders = _db.Orders.Where(o => o.CreatedAt >= fromUtc && o.CreatedAt < toUtc);

        var days = await orders
            .GroupBy(o => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(o.CreatedAt, StoreClock.TimeZoneId).Date)
            .Select(g => new DayTotals(
                g.Key,
                g.Count(),
                g.Count(o => o.Status == OrderStatus.Delivered),
                g.Count(o => o.Status == OrderStatus.Cancelled),
                g.Sum(o => o.Status == OrderStatus.Delivered && o.PaymentStatus == PaymentStatus.Paid ? o.TotalAmount : 0)))
            .ToListAsync(cancellationToken);
        var buckets = Bucket(period, days);

        var bestSellers = await _db.OrderItems
            .Where(i => i.Order.CreatedAt >= fromUtc && i.Order.CreatedAt < toUtc && i.Order.Status != OrderStatus.Cancelled)
            .GroupBy(i => new { i.ProductId, i.Product.Name })
            .Select(g => new { g.Key.Name, Quantity = g.Sum(i => i.Quantity), Amount = g.Sum(i => i.TotalPrice) })
            .OrderByDescending(x => x.Quantity).ThenByDescending(x => x.Amount).ThenBy(x => x.Name)
            .Take(ListSize)
            .ToListAsync(cancellationToken);

        var threshold = settings.LowStockThreshold;
        var sellable = _db.ProductVariants.Where(v => v.IsActive && v.Product.IsActive && !v.Product.IsDeleted);
        var lowStock = await sellable
            .Where(v => v.StockQuantity <= threshold)
            .OrderBy(v => v.StockQuantity).ThenBy(v => v.Product.Name).ThenBy(v => v.Sku)
            .Take(ListSize)
            .Select(v => new LowStockRow(v.Id, v.Product.Name, v.Size.Name, v.Color.Name, v.Sku, v.StockQuantity))
            .ToListAsync(cancellationToken);

        var recentOrders = await _db.Orders
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Take(ListSize)
            .Select(o => new RecentOrderRow(o.Id, o.OrderNumber, o.FirstName + " " + o.LastName, o.UserId == null, o.CreatedAt, o.TotalAmount, o.Status))
            .ToListAsync(cancellationToken);

        return new DashboardViewModel
        {
            Period = period,
            Currency = settings.Currency,
            Revenue = days.Sum(d => d.Revenue),
            OrderCount = days.Sum(d => d.Orders),
            DeliveredCount = days.Sum(d => d.Delivered),
            CancelledCount = days.Sum(d => d.Cancelled),
            RevenueChart = new BarChart("revenue", $"Gəlir, {settings.Currency}", "Gəlir",
                buckets.Select(b => new BarChartPoint(b.Label, b.Revenue, DisplayText.Money(b.Revenue, settings.Currency))).ToList()),
            OrdersChart = new BarChart("orders", "Sifariş sayı", "Sifariş",
                buckets.Select(b => new BarChartPoint(b.Label, b.Orders, DisplayText.Count(b.Orders))).ToList()),
            BestSellers = bestSellers.Select(x => new BestSellerRow(x.Name, x.Quantity, x.Amount)).ToList(),
            PendingCount = await _db.Orders.CountAsync(o => o.Status == OrderStatus.Pending, cancellationToken),
            PendingReviewCount = await _db.Reviews.CountAsync(r => r.Status == ReviewStatus.Pending, cancellationToken),
            ActiveProductCount = await _db.Products.CountAsync(p => p.IsActive && !p.IsDeleted, cancellationToken),
            CustomerCount = await _db.UserRoles.CountAsync(ur => _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Customer), cancellationToken),
            LowStockThreshold = threshold,
            LowStockCount = await sellable.CountAsync(v => v.StockQuantity > 0 && v.StockQuantity <= threshold, cancellationToken),
            OutOfStockCount = await sellable.CountAsync(v => v.StockQuantity == 0, cancellationToken),
            RecentOrders = recentOrders,
            LowStock = lowStock
        };
    }

    /// <summary>Sifarişsiz günlər də sıfırla göstərilir; uzun dövr aylara bölünür.</summary>
    private static List<(string Label, int Orders, decimal Revenue)> Bucket(ReportPeriod period, List<DayTotals> days)
    {
        var byDay = days.ToDictionary(d => d.Day);
        var all = Enumerable.Range(0, period.Days).Select(i => period.From.AddDays(i))
            .Select(day => byDay.TryGetValue(day, out var totals) ? totals : new DayTotals(day, 0, 0, 0, 0));
        var format = period.Days > DailyChartMaxDays ? "MM.yyyy" : "dd.MM";
        return all.GroupBy(d => d.Day.ToString(period.Days > DailyChartMaxDays ? "yyyy-MM" : "yyyy-MM-dd"))
            .Select(g => (g.First().Day.ToString(format), g.Sum(d => d.Orders), g.Sum(d => d.Revenue))).ToList();
    }

    private record DayTotals(DateTime Day, int Orders, int Delivered, int Cancelled, decimal Revenue);
}
