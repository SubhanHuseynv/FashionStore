using Microsoft.AspNetCore.Identity;

namespace FashionStore.Models.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = null!;
    public string? City { get; set; }
    public string? Address { get; set; }

    /// <summary>Admin hesabı deaktiv edə bilər; hesab silinmir, sifariş tarixçəsi qalır.</summary>
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    /// <summary>Formalarda ad və soyad ayrıdır, hesabda isə bir sahədə saxlanır.</summary>
    public (string First, string? Last) SplitName()
    {
        var parts = FullName.Split(' ', 2);
        return (parts[0], parts.Length > 1 ? parts[1] : null);
    }
}
