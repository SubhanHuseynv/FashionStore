namespace FashionStore.Models.Entities;

/// <summary>
/// Demo seed-in yaratdığı sətirləri admin məlumatından ayırır. Admin panel bu sahəni heç vaxt doldurmur,
/// seed və təmizləmə əmrləri isə yalnız <see cref="SeedKey"/> dolu olan sətirlərə toxunur.
/// </summary>
public interface ISeedOwned
{
    string? SeedKey { get; set; }
}
