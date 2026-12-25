using FashionStore.Models.Entities;
using Microsoft.AspNetCore.Identity;

namespace FashionStore.Data.Seed;

/// <summary>İlk admini Admin:Email və Admin:Password konfiqurasiyasından (User Secrets və ya environment) yaradır.</summary>
public class AdminSeeder
{
    public const int MinPasswordLength = 12;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IConfiguration _configuration;

    public AdminSeeder(ApplicationDbContext db, UserManager<ApplicationUser> users, IConfiguration configuration)
    {
        _db = db;
        _users = users;
        _configuration = configuration;
    }

    public async Task<string> RunAsync()
    {
        var email = _configuration["Admin:Email"]?.Trim();
        var password = _configuration["Admin:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Admin:Email və Admin:Password təyin edilməyib (README, \"İlk admin\" bölməsi).");
        if (password.Length < MinPasswordLength)
            throw new InvalidOperationException($"Admin şifrəsi ən azı {MinPasswordLength} simvol olmalıdır.");

        var existing = await _users.FindByEmailAsync(email);
        if (existing != null)
        {
            if (await _users.IsInRoleAsync(existing, Roles.Admin)) return "Bu e-poçtla admin artıq var, heç nə dəyişmədi.";
            // Hesabı kimin açdığı məlum deyil: admin e-poçtu ilə əvvəlcədən qeydiyyatdan keçən şəxs hüquq qazanmamalıdır
            throw new InvalidOperationException("Bu e-poçtla müştəri hesabı var, ona admin hüququ verilmədi. Başqa e-poçt seçin.");
        }

        var admin = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = "Administrator", CreatedAt = DateTime.UtcNow };
        await using var transaction = await _db.Database.BeginTransactionAsync();
        ThrowIfFailed(await _users.CreateAsync(admin, password));
        ThrowIfFailed(await _users.AddToRoleAsync(admin, Roles.Admin));
        await transaction.CommitAsync();
        return "Admin yaradıldı.";
    }

    private static void ThrowIfFailed(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
