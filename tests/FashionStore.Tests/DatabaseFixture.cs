using FashionStore.Data;
using FashionStore.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FashionStore.Tests;

/// <summary>
/// FASHIONSTORE_TEST_DB serverə bağlantıdır. Testlər həmin bazaya toxunmur: hər sinif öz müvəqqəti bazasını yaradır və silir.
/// </summary>
public class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (DatabaseFixture.ServerConnection == null) Skip = "FASHIONSTORE_TEST_DB təyin edilməyib.";
    }
}

public class DatabaseTheoryAttribute : TheoryAttribute
{
    public DatabaseTheoryAttribute()
    {
        if (DatabaseFixture.ServerConnection == null) Skip = "FASHIONSTORE_TEST_DB təyin edilməyib.";
    }
}

public class DatabaseFixture : IAsyncLifetime
{
    public static string? ServerConnection => Environment.GetEnvironmentVariable("FASHIONSTORE_TEST_DB");

    private string _connection = "";

    public ApplicationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(_connection).Options);

    public virtual async Task InitializeAsync()
    {
        if (ServerConnection == null) return;
        _connection = new NpgsqlConnectionStringBuilder(ServerConnection) { Database = $"fashionstore_test_{Guid.NewGuid():N}" }.ConnectionString;
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (ServerConnection == null) return;
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}

/// <summary>40 demo məhsulu olan baza; yalnız oxuyan testlər üçündür.</summary>
public class DemoDatabaseFixture : DatabaseFixture
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        if (ServerConnection == null) return;
        await using var db = CreateContext();
        await new BaseDataSeeder(db).RunAsync();
        await new DemoSeeder(db).RunAsync();
    }
}
