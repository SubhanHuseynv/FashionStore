using System.Linq.Expressions;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services;

/// <summary>
/// Admin paneldə müştəri hesabları. Admin hesabları burada görünmür və dəyişmir: admin özünü və ya başqa admini deaktiv edə bilməz.
/// Hesab silinmir, çünki sifarişlər ona bağlıdır.
/// </summary>
public class CustomerService
{
    private const int PageSize = 25;
    private static readonly OperationResult NotFound = OperationResult.Fail("Müştəri tapılmadı.");

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly AccountService _accounts;

    public CustomerService(ApplicationDbContext db, UserManager<ApplicationUser> users, AccountService accounts)
    {
        _db = db;
        _users = users;
        _accounts = accounts;
    }

    private IQueryable<ApplicationUser> Customers => _db.Users.Where(u =>
        !_db.UserRoles.Any(ur => ur.UserId == u.Id && _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Admin)));

    private Expression<Func<ApplicationUser, CustomerRow>> ToRow => u => new CustomerRow(u.Id, u.FullName, u.Email!, u.PhoneNumber, u.CreatedAt,
        _db.Orders.Count(o => o.UserId == u.Id),
        _db.Orders.Where(o => o.UserId == u.Id && o.Status == OrderStatus.Delivered && o.PaymentStatus == PaymentStatus.Paid).Sum(o => o.TotalAmount), u.IsActive, u.EmailConfirmed);

    public async Task<CustomerListViewModel> GetListAsync(CustomerFilter filter, CancellationToken cancellationToken)
    {
        var query = Customers;
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var text = SearchPattern.CreateRaw(filter.Q);
            var digits = new string(filter.Q.Where(char.IsDigit).ToArray());
            var phone = digits.Length >= 4 ? SearchPattern.CreateRaw(digits.TrimStart('0')) : null;
            query = query.Where(u => EF.Functions.ILike(u.FullName, text, SearchPattern.Escape) || EF.Functions.ILike(u.Email!, text, SearchPattern.Escape)
                || (phone != null && EF.Functions.Like(u.PhoneNumber!, phone, SearchPattern.Escape)));
        }
        if (filter.Status == CustomerFilter.Active) query = query.Where(u => u.IsActive);
        if (filter.Status == CustomerFilter.Inactive) query = query.Where(u => !u.IsActive);
        var rows = query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id).Select(ToRow);
        return new CustomerListViewModel(filter, await PagedList<CustomerRow>.CreateAsync(rows, filter.Page, PageSize, cancellationToken));
    }

    /// <param name="form">Səhv doldurulmuş forma yenidən göstəriləndə.</param>
    public async Task<CustomerDetailsViewModel?> GetDetailsAsync(Guid id, ProfileViewModel? form, int page, CancellationToken cancellationToken)
    {
        var customer = await Customers.Where(u => u.Id == id).Select(ToRow).SingleOrDefaultAsync(cancellationToken);
        if (customer == null) return null;
        var orders = await PagedList<CustomerOrder>.CreateAsync(_db.Orders.Where(o => o.UserId == id).OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Select(o => new CustomerOrder(o.Id, o.OrderNumber, o.CreatedAt, o.Status, o.TotalAmount)), page, PageSize, cancellationToken);
        var key = id.ToString();
        var history = await _db.AuditLogs.Where(a => a.EntityType == nameof(ApplicationUser) && a.EntityId == key).OrderByDescending(a => a.Id).Take(50)
            .Select(a => new CustomerEvent(a.Action, a.UserName, a.Reason, a.CreatedAt)).ToListAsync(cancellationToken);
        return new CustomerDetailsViewModel(customer, await _accounts.GetProfileAsync(id, form, cancellationToken), orders, history);
    }

    public async Task<OperationResult> UpdateAsync(Guid id, ProfileViewModel form, Guid adminId)
    {
        if (!await Customers.AnyAsync(u => u.Id == id)) return NotFound;
        // Audit silinmir, ona görə köhnə və yeni telefon, ünvan ora yazılmır
        await _db.AddAuditAsync(adminId, "CustomerUpdated", nameof(ApplicationUser), id);
        return await _accounts.UpdateProfileAsync(id, form);
    }

    /// <summary>Deaktiv edilən müştəri daxil ola bilmir, açıq sessiyaları bir dəqiqəyə qədər bağlanır. Sifarişləri dəyişmir.</summary>
    public async Task<OperationResult> SetActiveAsync(Guid id, CustomerStatusForm form, Guid adminId)
    {
        var user = await Customers.SingleOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound;
        if (user.IsActive == form.IsActive) return OperationResult.Success;
        var reason = string.IsNullOrWhiteSpace(form.Reason) ? null : form.Reason.Trim();
        if (!form.IsActive && reason == null) return OperationResult.Fail("Səbəbi yazın.");

        user.IsActive = form.IsActive;
        await _db.AddAuditAsync(adminId, form.IsActive ? "CustomerActivated" : "CustomerDeactivated", nameof(ApplicationUser), id, reason: reason);
        var result = await _users.UpdateSecurityStampAsync(user); // dəyişiklik və audit bir SaveChanges ilə yazılır
        return result.Succeeded ? OperationResult.Success : OperationResult.Fail(result.Errors.First().Description);
    }
}
