using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Settings;

/// <summary>Çatdırılma üsulları və şəhərləri. Hər şəhər yalnız bir üsula aiddir: checkout-da haqqı şəhər müəyyən edir.</summary>
public class DeliveryService
{
    private static readonly OperationResult NotFound = OperationResult.Fail("Çatdırılma üsulu tapılmadı.");
    private const string LastOne = "Şəhəri olan ən azı bir aktiv üsul qalmalıdır, əks halda sifariş vermək olmur.";

    private readonly ApplicationDbContext _db;
    private readonly StoreContext _store;

    public DeliveryService(ApplicationDbContext db, StoreContext store)
    {
        _db = db;
        _store = store;
    }

    public Task<List<DeliveryRow>> GetListAsync(CancellationToken cancellationToken) => _db.DeliveryMethods.OrderBy(m => m.DisplayOrder).ThenBy(m => m.Id)
        .Select(m => new DeliveryRow(m.Id, m.Name, m.Description, m.Price, m.Cities.Count, m.DisplayOrder, m.IsActive)).ToListAsync(cancellationToken);

    public async Task<DeliveryForm?> GetFormAsync(int id, CancellationToken cancellationToken)
    {
        var method = await _db.DeliveryMethods.AsNoTracking().Include(m => m.Cities).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        return method == null ? null : new DeliveryForm
        {
            Id = method.Id, Name = method.Name, Description = method.Description, Price = method.Price, DisplayOrder = method.DisplayOrder, IsActive = method.IsActive,
            Cities = string.Join("\n", method.Cities.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).Select(c => c.Name))
        };
    }

    public async Task<OperationResult> SaveAsync(DeliveryForm form, Guid adminId)
    {
        var method = form.Id == 0 ? new DeliveryMethod() : await _db.DeliveryMethods.Include(m => m.Cities).SingleOrDefaultAsync(m => m.Id == form.Id);
        if (method == null) return NotFound;
        if (!form.IsActive && !await HasOtherActiveAsync(form.Id)) return OperationResult.Fail(LastOne, nameof(form.IsActive));

        var names = form.CityNames;
        var taken = (await _db.DeliveryCities.Where(c => c.DeliveryMethodId != form.Id).Select(c => new { c.Name, Method = c.DeliveryMethod.Name }).ToListAsync())
            .FirstOrDefault(c => names.Contains(c.Name, StringComparer.OrdinalIgnoreCase));
        if (taken != null) return OperationResult.Fail($"{taken.Name} artıq \"{taken.Method}\" üsulundadır. Əvvəl oradan silin.", nameof(form.Cities));

        method.Name = form.Name!.Trim();
        method.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
        method.Price = form.Price!.Value;
        method.DisplayOrder = form.DisplayOrder ?? 0;
        method.IsActive = form.IsActive;

        var before = method.Cities.Select(c => c.Name).ToList();
        _db.DeliveryCities.RemoveRange(method.Cities.Where(c => !names.Contains(c.Name, StringComparer.OrdinalIgnoreCase)));
        for (var i = 0; i < names.Count; i++)
        {
            var city = method.Cities.Find(c => c.Name.Equals(names[i], StringComparison.OrdinalIgnoreCase));
            if (city == null) method.Cities.Add(city = new DeliveryCity());
            (city.Name, city.DisplayOrder, city.IsActive) = (names[i], i, true);
        }

        if (form.Id == 0)
        {
            _db.DeliveryMethods.Add(method);
        }
        else
        {
            var changes = _db.Changes(method);
            if (names.Except(before).Any() || before.Except(names).Any()) changes["Cities"] = new object?[] { before, names };
            if (changes.Count > 0) await _db.AddAuditAsync(adminId, "DeliveryUpdated", nameof(DeliveryMethod), method.Id, changes);
        }
        return await SaveChangesAsync();
    }

    public async Task<OperationResult> DeleteAsync(int id, Guid adminId)
    {
        var method = await _db.DeliveryMethods.Include(m => m.Cities).SingleOrDefaultAsync(m => m.Id == id);
        if (method == null) return NotFound;
        if (!await HasOtherActiveAsync(id)) return OperationResult.Fail(LastOne);
        await _db.AddAuditAsync(adminId, "DeliveryDeleted", nameof(DeliveryMethod), id, new { method.Name, method.Price });
        _db.DeliveryCities.RemoveRange(method.Cities);
        _db.DeliveryMethods.Remove(method); // sifarişlərdə üsulun adı və haqqı ayrıca saxlanıb
        return await SaveChangesAsync();
    }

    private Task<bool> HasOtherActiveAsync(int id) => _db.DeliveryMethods.AnyAsync(m => m.Id != id && m.IsActive && m.Cities.Any(c => c.IsActive));

    private async Task<OperationResult> SaveChangesAsync()
    {
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return OperationResult.Fail("Bu adda üsul və ya şəhər artıq var.", nameof(DeliveryForm.Name));
        }
        await _store.ReloadAsync();
        return OperationResult.Success;
    }
}
