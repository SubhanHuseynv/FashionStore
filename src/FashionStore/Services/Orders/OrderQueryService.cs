using System.Linq.Expressions;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Catalog;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Orders;

/// <summary>Sifarişlərin oxunması: admin hamısını, müştəri isə yalnız öz hesabındakıları görür.</summary>
public class OrderQueryService
{
    private const int PageSize = 25;
    private const int CustomerPageSize = 10;

    private readonly ApplicationDbContext _db;

    public OrderQueryService(ApplicationDbContext db) => _db = db;

    public async Task<OrderListViewModel> GetListAsync(OrderFilter filter, CancellationToken cancellationToken)
    {
        var query = _db.Orders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var text = SearchPattern.CreateRaw(filter.Q);
            // "050 123 45 67" bazada "+994501234567" kimidir
            var digits = new string(filter.Q.Where(char.IsDigit).ToArray());
            var phone = digits.Length >= 4 ? SearchPattern.CreateRaw(digits.TrimStart('0')) : null;
            query = query.Where(o => EF.Functions.Like(o.OrderNumber, text, SearchPattern.Escape)
                || EF.Functions.ILike(o.FirstName + " " + o.LastName, text, SearchPattern.Escape)
                || (phone != null && EF.Functions.Like(o.PhoneNumber, phone, SearchPattern.Escape)));
        }
        if (filter.Customer == OrderFilter.Guest) query = query.Where(o => o.UserId == null);
        if (filter.Customer == OrderFilter.Registered) query = query.Where(o => o.UserId != null);
        if (filter.From is { Year: > 1900 and < 9000 } from)
        {
            var start = StoreClock.ToUtc(from.Date);
            query = query.Where(o => o.CreatedAt >= start);
        }
        if (filter.To is { Year: > 1900 and < 9000 } to)
        {
            var end = StoreClock.ToUtc(to.Date.AddDays(1));
            query = query.Where(o => o.CreatedAt < end);
        }

        var counts = await query.GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        if (filter.Status is { } status) query = query.Where(o => o.Status == status);
        var rows = query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Select(o => new OrderRow(o.Id, o.OrderNumber, o.FirstName + " " + o.LastName,
            o.UserId == null, o.PhoneNumber, o.City, o.CreatedAt, o.Items.Sum(i => i.Quantity), o.TotalAmount, o.Status, o.PaymentStatus));
        return new OrderListViewModel(filter, await PagedList<OrderRow>.CreateAsync(rows, filter.Page, PageSize, cancellationToken), counts);
    }

    public async Task<OrderDetailsViewModel?> GetDetailsAsync(int id, CancellationToken cancellationToken)
    {
        // Versiya sifarişlə bir sorğuda oxunur: ekrandakı vəziyyətlə uyğun gəlməlidir
        var row = await _db.Orders.AsNoTracking().Include(o => o.Items.OrderBy(i => i.Id)).Include(o => o.StatusHistory.OrderByDescending(h => h.Id))
            .AsSingleQuery().Where(o => o.Id == id).Select(o => new { Order = o, AccountEmail = o.User!.Email, Version = EF.Property<uint>(o, "xmin") })
            .SingleOrDefaultAsync(cancellationToken);
        return row == null ? null : new OrderDetailsViewModel(row.Order, row.AccountEmail, row.Version);
    }

    /// <summary>Müştəriyə göstərilən surət: link və hesab səhifələri üçün eynidir.</summary>
    internal static readonly Expression<Func<Order, OrderViewModel>> ToView = o => new OrderViewModel(
        o.OrderNumber, o.FirstName, o.Status, o.PaymentStatus, o.CreatedAt, o.City, o.DeliveryMethodName, o.Subtotal, o.DeliveryFee, o.TotalAmount,
        o.Items.OrderBy(i => i.Id).Select(i => new OrderLine(i.ProductName, i.Color, i.Size, i.Quantity, i.UnitPrice, i.TotalPrice, i.ImageUrl)).ToList());

    public Task<PagedList<CustomerOrderRow>> GetCustomerListAsync(Guid userId, int page, CancellationToken cancellationToken) =>
        PagedList<CustomerOrderRow>.CreateAsync(_db.Orders.Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Select(o => new CustomerOrderRow(o.OrderNumber, o.CreatedAt, o.Status, o.TotalAmount, o.Items.Sum(i => i.Quantity),
                o.Items.OrderBy(i => i.Id).Select(i => i.ImageUrl).Take(4).ToList())), page, CustomerPageSize, cancellationToken);

    /// <summary>Sahiblik sorğunun içindədir: başqasının sifarişi mövcud olmayan sifariş kimi null qaytarır.</summary>
    public async Task<CustomerOrderViewModel?> GetCustomerOrderAsync(Guid userId, string orderNumber, CancellationToken cancellationToken)
    {
        var own = _db.Orders.Where(o => o.UserId == userId && o.OrderNumber == orderNumber);
        var order = await own.Select(ToView).SingleOrDefaultAsync(cancellationToken);
        if (order == null) return null;
        var contact = await own.Select(o => new { o.LastName, o.PhoneNumber, o.Address, o.PostalCode, o.Note }).SingleAsync(cancellationToken);
        var history = await own.SelectMany(o => o.StatusHistory).Where(h => h.FromStatus != h.ToStatus).OrderBy(h => h.Id)
            .Select(h => new { h.ToStatus, h.CreatedAt }).ToListAsync(cancellationToken);
        // Düzəlişlərin səbəbi və admini müştəriyə göstərilmir: yalnız keçilmiş mərhələlər və son tarixləri
        var steps = Enum.GetValues<OrderStatus>()
            .Where(s => order.Status == OrderStatus.Cancelled ? s is OrderStatus.Pending or OrderStatus.Cancelled : s <= order.Status)
            .Select(s => (Status: s, At: history.LastOrDefault(h => h.ToStatus == s)?.CreatedAt)).Where(s => s.At != null)
            .Select(s => new OrderStep(s.Status, s.At!.Value)).ToList();
        var reviewable = order.Status != OrderStatus.Delivered ? new List<ReviewableProduct>() : await _db.Products.Visible()
            .Where(p => own.SelectMany(o => o.Items).Any(i => i.ProductId == p.Id)).OrderBy(p => p.Name)
            .Select(p => new ReviewableProduct(p.Name, p.Slug, _db.Reviews.Any(r => r.UserId == userId && r.ProductId == p.Id))).ToListAsync(cancellationToken);
        return new CustomerOrderViewModel(order, $"{order.FirstName} {contact.LastName}", contact.PhoneNumber, contact.Address, contact.PostalCode, contact.Note, steps, reviewable);
    }
}
