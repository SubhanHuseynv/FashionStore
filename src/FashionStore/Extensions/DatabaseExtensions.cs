using System.Data.Common;
using FashionStore.Data;
using FashionStore.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace FashionStore.Extensions;

public static class DatabaseExtensions
{
    public const string ConnectionName = "DefaultConnection";
    private static readonly DatabaseCircuit Circuit = new();

    public static IServiceCollection AddStoreDatabase(this IServiceCollection services)
    {
        services.AddDbContext<ApplicationDbContext>((provider, options) =>
        {
            var connection = provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionName);
            if (string.IsNullOrWhiteSpace(connection))
            {
                throw new InvalidOperationException(
                    "Baza bağlantısı təyin edilməyib. User Secrets-də \"ConnectionStrings:DefaultConnection\" və ya " +
                    "ConnectionStrings__DefaultConnection environment variable dəyərini yazın (README, \"Baza\" bölməsi).");
            }
            options.UseNpgsql(WithConnectTimeout(connection)).AddInterceptors(Circuit);
            // EF istisna atdığı hər xətanı əvvəlcə özü də yazır, tutulub emal olunanları da. İstisna onsuz da bir dəfə loga düşür
            options.ConfigureWarnings(warnings => warnings.Log(
                (CoreEventId.QueryIterationFailed, LogLevel.Debug), (CoreEventId.SaveChangesFailed, LogLevel.Debug),
                (RelationalEventId.CommandError, LogLevel.Debug), (RelationalEventId.ConnectionError, LogLevel.Debug), (RelationalEventId.TransactionError, LogLevel.Debug)));
        });
        services.AddScoped<BaseDataSeeder>();
        services.AddScoped<DemoSeeder>();
        services.AddScoped<DemoCleaner>();
        services.AddScoped<AdminSeeder>();
        return services;
    }

    /// <summary>Qoşulma üçün standart 15 saniyə səhifəyə çoxdur. Bağlantıda "Timeout" yazılıbsa, o qalır.</summary>
    private static string WithConnectTimeout(string connection)
    {
        if (new DbConnectionStringBuilder { ConnectionString = connection }.ContainsKey("Timeout")) return connection;
        return new NpgsqlConnectionStringBuilder(connection) { Timeout = 5 }.ConnectionString;
    }

    /// <summary>"dotnet run -- seed-demo" kimi əmrlər. Əmr tanınmırsa null qaytarır və sayt adi qaydada açılır.</summary>
    public static async Task<int?> RunDatabaseCommandAsync(this WebApplication app, string[] args)
    {
        var command = args.FirstOrDefault();
        if (command is not ("seed-base" or "create-admin" or "seed-demo" or "clean-demo")) return null;

        Console.OutputEncoding = System.Text.Encoding.UTF8; // Windows konsolu standart olaraq "ə" hərfini göstərmir
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        try
        {
            switch (command)
            {
                case "seed-base":
                    Console.WriteLine(await services.GetRequiredService<BaseDataSeeder>().RunAsync());
                    break;
                case "create-admin":
                    Console.WriteLine(await services.GetRequiredService<AdminSeeder>().RunAsync());
                    break;
                case "seed-demo":
                    var seeded = await services.GetRequiredService<DemoSeeder>().RunAsync();
                    Console.WriteLine($"Demo məhsullar: {seeded.Added} əlavə olundu, {seeded.Restored} bərpa olundu, {seeded.Unchanged} artıq mövcuddur.");
                    break;
                case "clean-demo":
                    var cleaned = await services.GetRequiredService<DemoCleaner>().RunAsync();
                    Console.WriteLine($"Demo məhsullar: {cleaned.Removed} silindi, {cleaned.Archived} arxivləndi (sifarişi var).");
                    break;
            }
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException or DbUpdateException)
        {
            Console.Error.WriteLine($"\"{command}\" icra olunmadı, heç nə dəyişmədi: {exception.InnerException?.Message ?? exception.Message}");
            return 1;
        }
    }
}
