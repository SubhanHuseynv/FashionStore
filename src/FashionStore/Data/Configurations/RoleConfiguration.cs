using FashionStore.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FashionStore.Data.Configurations;

/// <summary>Rollar migration ilə yaranır: qeydiyyat heç vaxt mövcud olmayan rola görə uğursuz olmur.</summary>
public class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder) => builder.HasData(
        Create("6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a01", Roles.Admin),
        Create("6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a02", Roles.Customer));

    private static IdentityRole<Guid> Create(string id, string name) => new()
    {
        Id = Guid.Parse(id), Name = name, NormalizedName = name.ToUpperInvariant(), ConcurrencyStamp = id
    };
}
