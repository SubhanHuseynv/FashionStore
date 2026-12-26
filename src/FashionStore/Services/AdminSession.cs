using System.Globalization;
using System.Security.Claims;
using FashionStore.Models.Entities;
using Microsoft.AspNetCore.Authentication;

namespace FashionStore.Services;

/// <summary>
/// Admin sessiyası müştərininkindən qısadır: brauzer bağlananda, 2 saat istifadə olunmayanda və istənilən halda 12 saatdan sonra bitir.
/// Son hədd cookie-nin içindədir (şifrələnib): hər sorğu cookie-ni təzələyir, bu hədd isə uzanmır.
/// </summary>
public static class AdminSession
{
    public static readonly TimeSpan Idle = TimeSpan.FromHours(2);
    public static readonly TimeSpan Maximum = TimeSpan.FromHours(12);
    private const string EndsAtKey = "admin.ends";

    public static void Shorten(ClaimsPrincipal? principal, AuthenticationProperties properties, DateTimeOffset now)
    {
        if (principal?.IsInRole(Roles.Admin) != true) return;
        properties.IsPersistent = false;
        properties.IssuedUtc = now;
        properties.ExpiresUtc = now + Idle;
        // Şifrə dəyişəndə cookie yenidən yazılır, amma sessiyanın sonu əvvəlki qalır
        if (!properties.Items.ContainsKey(EndsAtKey)) properties.Items[EndsAtKey] = (now + Maximum).ToString("O", CultureInfo.InvariantCulture);
    }

    /// <summary>Həddi olmayan admin cookie-si bu qaydadan əvvəl verilib, o da bitmiş sayılır.</summary>
    public static bool IsOver(ClaimsPrincipal? principal, AuthenticationProperties properties, DateTimeOffset now) => principal?.IsInRole(Roles.Admin) == true
        && !(properties.Items.TryGetValue(EndsAtKey, out var value) && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var endsAt) && now < endsAt);
}
