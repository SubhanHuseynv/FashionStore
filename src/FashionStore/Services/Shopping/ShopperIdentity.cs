using System.Security.Claims;

namespace FashionStore.Services.Shopping;

/// <summary>Səbətin və istək siyahısının sahibi: ya istifadəçi, ya da qonaq tokeninin hash-i.</summary>
public record Shopper(Guid? UserId, string? GuestTokenHash);

/// <summary>
/// Sorğunu göndərənin kim olduğunu yalnız giriş sessiyasından və ya qonaq cookie-sindən müəyyən edir.
/// Cookie-də təsadüfi 256 bitlik token var, bazada isə yalnız onun hash-i: baza oxunsa belə, səbətə giriş vermir.
/// </summary>
public class ShopperIdentity
{
    public const string CookieName = "fs.guest";
    public static readonly TimeSpan GuestLifetime = TimeSpan.FromDays(60);

    private readonly HttpContext _http;
    private readonly CookieSecurePolicy _security;

    public ShopperIdentity(HttpContext http, CookieSecurePolicy security)
    {
        _http = http;
        _security = security;
    }

    /// <summary>Hələ heç nə əlavə etməmiş qonaq üçün null.</summary>
    public Shopper? Current
    {
        get
        {
            if (_http.User.Identity?.IsAuthenticated == true)
                return Guid.TryParse(_http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? new Shopper(id, null) : null;
            return GuestTokenHash is { } hash ? new Shopper(null, hash) : null;
        }
    }

    public string? GuestTokenHash => ReadToken() is { } token ? SecretToken.Hash(token) : null;

    /// <summary>Yazma əməliyyatı üçün: qonağa token verir və ya mövcud cookie-nin müddətini uzadır.</summary>
    public Shopper GetOrCreate()
    {
        if (_http.User.Identity?.IsAuthenticated == true) return Current ?? throw new InvalidOperationException("Sessiyada istifadəçi id-si yoxdur.");
        var token = ReadToken() ?? SecretToken.Create();
        _http.Response.Cookies.Append(CookieName, token, Options(GuestLifetime));
        return new Shopper(null, SecretToken.Hash(token));
    }

    public void ForgetGuest() => _http.Response.Cookies.Delete(CookieName, Options(null));

    private string? ReadToken() => _http.Request.Cookies[CookieName] is { } token && SecretToken.IsValid(token) ? token : null;

    private CookieOptions Options(TimeSpan? maxAge) => new()
    {
        HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true, MaxAge = maxAge,
        Secure = _security == CookieSecurePolicy.Always || _http.Request.IsHttps
    };
}
