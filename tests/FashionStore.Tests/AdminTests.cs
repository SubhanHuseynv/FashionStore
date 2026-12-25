using System.Net;
using System.Reflection;
using FashionStore.Areas.Admin.Controllers;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Data.Seed;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

public class AdminTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public AdminTests(DatabaseFixture database) => _database = database;

    [Fact]
    public void Every_admin_controller_requires_admin_role()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t) && t.Namespace!.StartsWith("FashionStore.Areas.Admin")).ToList();
        Assert.NotEmpty(controllers);
        Assert.All(controllers, c =>
        {
            Assert.True(typeof(AdminController).IsAssignableFrom(c), c.Name);
            Assert.Contains(c.GetCustomAttributes<AuthorizeAttribute>(true), a => a.Roles == Roles.Admin);
            Assert.Empty(c.GetCustomAttributes<AllowAnonymousAttribute>(true));
            Assert.DoesNotContain(c.GetMethods(), m => m.IsDefined(typeof(AllowAnonymousAttribute), true));
        });
    }

    [DatabaseFact]
    public async Task Only_admin_opens_the_panel()
    {
        var email = NewEmail();
        const string adminPassword = "uzun-admin-parolu";
        using var app = Create(_database, null, ("Admin:Email", email), ("Admin:Password", adminPassword));
        using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AdminSeeder>().RunAsync();

        var anonymous = await CreateClient(app).GetAsync("/admin");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/hesab/giris?returnUrl=%2Fadmin", anonymous.Headers.Location!.ToString());

        var customer = CreateClient(app);
        await RegisterAsync(customer, NewEmail());
        var denied = await customer.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        var page = await customer.GetAsync(denied.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        Assert.DoesNotContain("İdarə paneli", await customer.GetStringAsync("/hesab"));

        var admin = CreateClient(app);
        Assert.Equal("/admin", (await LoginAsync(admin, email, adminPassword, "/admin")).Headers.Location?.ToString());
        foreach (var url in new[] { "/admin", "/admin?days=7", "/admin?from=2026-01-01&to=2026-12-01", "/admin?days=abc&from=xx" })
        {
            var response = await admin.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Ən çox satılanlar", await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.CacheControl!.NoStore);
        }
        Assert.Contains("href=\"/admin\"", await admin.GetStringAsync("/hesab"));
    }
}

public class DashboardTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public DashboardTests(DatabaseFixture database) => _database = database;

    private static async Task AddOrderAsync(ApplicationDbContext db, int variantId, string createdUtc, OrderStatus status, PaymentStatus payment)
    {
        var order = await TestData.AddOrderAsync(db, variantId); // 50 AZN + 5 AZN çatdırılma
        order.CreatedAt = DateTime.Parse(createdUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);
        order.Status = status;
        order.PaymentStatus = payment;
        await db.SaveChangesAsync();
    }

    [DatabaseFact]
    public async Task Numbers_follow_status_payment_and_baku_time()
    {
        await using var db = _database.CreateContext();
        var category = new Category { Name = "K", Slug = "k" };
        var size = new Size { Name = "M" };
        var color = new Color { Name = "Qara", Slug = "qara", HexCode = "#000000" };
        var first = (await TestData.AddAdminProductAsync(db, category, size, color, "bir")).Variants[0];
        var second = (await TestData.AddAdminProductAsync(db, category, size, color, "iki")).Variants[0];
        var archived = await TestData.AddAdminProductAsync(db, category, size, color, "arxiv");
        archived.IsDeleted = true;
        first.StockQuantity = 0;
        second.StockQuantity = 5; // həddin özü də "azalır" sayılır
        await db.SaveChangesAsync();

        await AddOrderAsync(db, first.Id, "2026-12-01T10:00:00Z", OrderStatus.Delivered, PaymentStatus.Paid);
        await AddOrderAsync(db, first.Id, "2026-12-01T20:30:00Z", OrderStatus.Delivered, PaymentStatus.Paid); // Bakıda artıq 2 dekabr
        await AddOrderAsync(db, first.Id, "2026-12-02T10:00:00Z", OrderStatus.Delivered, PaymentStatus.Refunded);
        await AddOrderAsync(db, second.Id, "2026-12-02T11:00:00Z", OrderStatus.Pending, PaymentStatus.Pending);
        await AddOrderAsync(db, second.Id, "2026-12-02T12:00:00Z", OrderStatus.Cancelled, PaymentStatus.Pending);
        await AddOrderAsync(db, second.Id, "2026-12-03T20:00:00Z", OrderStatus.Delivered, PaymentStatus.Paid); // Bakıda 4 dekabr: dövrdən kənar

        var result = await new DashboardService(db).GetAsync(new ReportPeriod(new(2026, 12, 1), new(2026, 12, 3), null), default);

        Assert.Equal(110m, result.Revenue);
        Assert.Equal(5, result.OrderCount);
        Assert.Equal(3, result.DeliveredCount);
        Assert.Equal(1, result.CancelledCount);
        Assert.Equal(1, result.PendingCount);
        Assert.Equal(new[] { 55m, 55m, 0m }, result.RevenueChart.Points.Select(p => p.Value));
        Assert.Equal(new[] { 1m, 4m, 0m }, result.OrdersChart.Points.Select(p => p.Value));
        Assert.Equal(new[] { 3, 1 }, result.BestSellers.Select(b => b.Quantity)); // ləğv sayılmır
        Assert.Equal(2, result.ActiveProductCount);
        Assert.Equal(1, result.LowStockCount);
        Assert.Equal(1, result.OutOfStockCount);
        Assert.Equal(new[] { 0, 5 }, result.LowStock.Select(s => s.StockQuantity));
        Assert.Equal(6, result.RecentOrders.Count);
        Assert.True(result.RecentOrders[0].IsGuest);

        // Uzun dövr aylara bölünür, cəm dəyişmir
        var year = await new DashboardService(db).GetAsync(new ReportPeriod(new(2026, 1, 1), new(2026, 12, 31), null), default);
        Assert.Equal(12, year.RevenueChart.Points.Count);
        Assert.Equal(165m, year.RevenueChart.Points[^1].Value);
    }
}
