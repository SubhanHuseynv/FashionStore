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
}
