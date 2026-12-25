using Microsoft.EntityFrameworkCore;

namespace FashionStore.Data.Seed;

internal static class SeedLock
{
    /// <summary>Eyni anda iki seed və ya təmizləmə əmri işləməsin. Kilid transaction bitəndə açılır.</summary>
    public static Task AcquireAsync(ApplicationDbContext db) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(724051)");
}
