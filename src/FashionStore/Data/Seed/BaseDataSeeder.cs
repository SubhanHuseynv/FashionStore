using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Data.Seed;

/// <summary>Mağazanın işləməsi üçün zəruri başlanğıc məlumat. Cədvəldə artıq sətir varsa, ona toxunmur.</summary>
public class BaseDataSeeder
{
    private static readonly string[] BakuCities = { "Bakı", "Sumqayıt", "Xırdalan" };

    private static readonly string[] RegionCities =
    {
        "Gəncə", "Mingəçevir", "Şirvan", "Naxçıvan", "Lənkəran", "Şəki", "Yevlax", "Xankəndi", "Şuşa", "Quba", "Qusar",
        "Xaçmaz", "Qəbələ", "İsmayıllı", "Şamaxı", "Zaqatala", "Balakən", "Bərdə", "Ağdam", "Füzuli", "Göyçay", "Kürdəmir",
        "Sabirabad", "Salyan", "Masallı", "Astara", "Tovuz", "Qazax", "Şəmkir"
    };

    private readonly ApplicationDbContext _db;

    public BaseDataSeeder(ApplicationDbContext db) => _db = db;

    public async Task<string> RunAsync()
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        await SeedLock.AcquireAsync(_db);

        var addSettings = !await _db.StoreSettings.AnyAsync();
        if (addSettings)
        {
            _db.StoreSettings.Add(new StoreSettings { StoreName = StoreSettings.DefaultName, FreeDeliveryThreshold = 100, UpdatedAt = DateTime.UtcNow });
        }

        var addDelivery = !await _db.DeliveryMethods.AnyAsync();
        if (addDelivery)
        {
            _db.DeliveryMethods.AddRange(
                CreateMethod("Kuryer, Bakı", "1–2 iş günü", 5, 0, BakuCities, 0),
                CreateMethod("Poçt, regionlar", "3–5 iş günü", 7, 1, RegionCities, BakuCities.Length));
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return $"Ayarlar: {(addSettings ? "yaradıldı" : "mövcuddur, dəyişmədi")}. Çatdırılma: {(addDelivery ? "yaradıldı" : "mövcuddur, dəyişmədi")}.";
    }

    private static DeliveryMethod CreateMethod(string name, string description, decimal price, int order, string[] cities, int cityOffset)
    {
        var method = new DeliveryMethod { Name = name, Description = description, Price = price, DisplayOrder = order };
        method.Cities.AddRange(cities.Select((city, i) => new DeliveryCity { Name = city, DisplayOrder = cityOffset + i }));
        return method;
    }
}
