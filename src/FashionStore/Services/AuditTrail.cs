using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using FashionStore.Data;
using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services;

public static class AuditTrail
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    /// <summary>Qeyd növbəti SaveChanges ilə, dəyişiklik ilə eyni vaxtda yazılır. details-ə şəxsi məlumat verilmir: qeyd silinmir.</summary>
    public static async Task AddAuditAsync(this ApplicationDbContext db, Guid adminId, string action, string entityType, object entityId, object? details = null, string? reason = null)
    {
        var admin = await db.Users.Where(u => u.Id == adminId).Select(u => u.FullName).SingleAsync();
        db.AuditLogs.Add(new AuditLog
        {
            Action = action, EntityType = entityType, EntityId = entityId.ToString()!, UserId = adminId, UserName = admin, Reason = reason,
            Details = details == null ? null : JsonSerializer.Serialize(details, Json), CreatedAt = DateTime.UtcNow
        });
    }

    /// <summary>Dəyişmiş sahələrin köhnə və yeni dəyəri.</summary>
    public static Dictionary<string, object?[]> Changes(this ApplicationDbContext db, object entity)
    {
        var entry = db.Entry(entity);
        entry.DetectChanges();
        return entry.Properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue) && p.Metadata.Name != "UpdatedAt")
            .ToDictionary(p => p.Metadata.Name, p => new[] { p.OriginalValue, p.CurrentValue });
    }
}
