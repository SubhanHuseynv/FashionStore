using System.Text;
using System.Text.Encodings.Web;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Filters;
using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Email;
using FashionStore.Services.Shopping;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FashionStore.Services;

public class AccountService
{
    public const string ConfirmationSubject = "E-poçtunuzu təsdiqləyin";
    private const string LockedOut = "Çox sayda səhv cəhd oldu. 15 dəqiqə sonra yenidən yoxlayın.";

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IdentityErrorDescriber _errors;
    private readonly EmailQueue _emails;
    private readonly AttemptLimiter _limiter;
    private readonly GuestDataService _guestData;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AccountService> _logger;

    public AccountService(ApplicationDbContext db, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        IdentityErrorDescriber errors, EmailQueue emails, AttemptLimiter limiter, GuestDataService guestData, IConfiguration configuration, ILogger<AccountService> logger)
    {
        _db = db;
        _users = users;
        _signIn = signIn;
        _errors = errors;
        _emails = emails;
        _limiter = limiter;
        _guestData = guestData;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>Səbəb bildirilmir: səhv şifrə, bağlı, deaktiv və mövcud olmayan hesab eyni nəticəni verir.</summary>
    public async Task<bool> LoginAsync(LoginViewModel model)
    {
        var user = await _users.FindByEmailAsync(model.Email!.Trim());
        if (user == null)
        {
            SpendHashTime(model.Password!);
            return false;
        }
        var wasLockedOut = await _users.IsLockedOutAsync(user);
        var result = await _signIn.PasswordSignInAsync(user, model.Password!, isPersistent: true, lockoutOnFailure: true);
        if (result.IsNotAllowed || wasLockedOut) SpendHashTime(model.Password!); // bu halda Identity şifrəni yoxlamır
        if (result.Succeeded) await _guestData.MoveToAccountAsync(user.Id);
        else if (result.IsLockedOut) _logger.LogWarning("Bağlı hesaba giriş cəhdi: {UserId}", user.Id);
        else _logger.LogInformation("Uğursuz giriş: {UserId}", user.Id);
        return result.Succeeded;
    }

    /// <summary>Cavab müddəti hesabın olmadığını, bağlı və ya deaktiv olduğunu göstərməsin.</summary>
    private void SpendHashTime(string password) => _users.PasswordHasher.HashPassword(new ApplicationUser(), password);

    /// <summary>
    /// Hesab e-poçtdakı link açılana qədər işləmir. Ünvanla hesabın olub-olmaması cavabda bildirilmir: hər halda eyni səhifə açılır, fərq yalnız məktubdadır.
    /// Təsdiqlənməmiş hesabı yeni qeydiyyat əvəz edir: başqasının ünvanını əvvəlcədən tutmaq olmur.
    /// </summary>
    public async Task<IdentityResult> RegisterAsync(RegisterViewModel model)
    {
        var baseUrl = BaseUrl("qeydiyyat");
        if (baseUrl == null) return IdentityResult.Failed(new IdentityError { Code = "Unavailable", Description = "Qeydiyyat hazırda işləmir. Bir az sonra yenidən cəhd edin." });
        var (email, password) = (model.Email!.Trim(), model.Password!);
        var user = new ApplicationUser { UserName = email, Email = email };
        // Şifrənin xətası hesab axtarılmazdan əvvəl qayıdır, hesabdan asılı deyil
        foreach (var validator in _users.PasswordValidators)
            if (await validator.ValidateAsync(_users, user, password) is { Succeeded: false } invalid) return invalid;

        var existing = await _users.FindByEmailAsync(email);
        // Hədd ünvana görədir: kiminsə poçtunu məktubla doldurmaq olmasın
        if (existing is { IsActive: false } || !_limiter.TryAcquire(AttemptKind.Registration, _users.NormalizeEmail(email)))
        {
            SpendHashTime(password);
            _emails.AddDecoy(_db);
        }
        else if (existing is { EmailConfirmed: true })
        {
            SpendHashTime(password);
            _emails.Add(_db, new EmailMessage(existing.Email!, "Hesabınız artıq var",
                $"<p>Salam.</p><p>Bu ünvanla yenidən qeydiyyat cəhdi oldu, amma hesabınız artıq var. <a href=\"{baseUrl}/hesab/giris\">Daxil olun</a> və ya <a href=\"{baseUrl}/hesab/sifre-berpasi\">şifrəni bərpa edin</a>.</p>" +
                "<p>Bunu siz etməmisinizsə, məktubu nəzərə almayın, hesabınız dəyişməyib.</p>"));
        }
        else
        {
            user = existing ?? user;
            user.FullName = $"{model.FirstName!.Trim()} {model.LastName!.Trim()}";
            user.PhoneNumber = PhoneNumbers.Normalize(model.PhoneNumber);
            user.CreatedAt = DateTime.UtcNow;
            await using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                if (existing == null)
                {
                    var created = await _users.CreateAsync(user, password);
                    if (created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName))) return IdentityResult.Success;
                    if (!created.Succeeded) return created;
                    var role = await _users.AddToRoleAsync(user, Roles.Customer);
                    if (!role.Succeeded) return role;
                }
                else
                {
                    user.PasswordHash = _users.PasswordHasher.HashPassword(user, password);
                    var updated = await _users.UpdateSecurityStampAsync(user); // əvvəlki qeydiyyatın linki daha işləmir
                    if (!updated.Succeeded) return IdentityResult.Success; // eyni anda başqa sorğu dəyişib, link ondan gedir
                }
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return IdentityResult.Success; // iki eyni qeydiyyat paralel göndərilib: linki birinci göndərir
            }
            var link = $"{baseUrl}/hesab/tesdiq?userId={user.Id}&token={Encode(await _users.GenerateEmailConfirmationTokenAsync(user))}"
                + (string.IsNullOrEmpty(model.ReturnUrl) ? "" : "&returnUrl=" + Uri.EscapeDataString(model.ReturnUrl));
            _emails.Add(_db, new EmailMessage(user.Email!, ConfirmationSubject,
                $"<p>Salam.</p><p>Qeydiyyatı tamamlamaq üçün <a href=\"{HtmlEncoder.Default.Encode(link)}\">bu linkə keçin</a> və şifrənizi yazın. Link 2 saat etibarlıdır.</p>" +
                "<p>Qeydiyyatdan siz keçməmisinizsə, məktubu nəzərə almayın: hesab təsdiqlənmir və silinir.</p>"));
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            _emails.Wake();
            return IdentityResult.Success;
        }
        await _db.SaveChangesAsync();
        _emails.Wake();
        return IdentityResult.Success;
    }

    /// <summary>
    /// Link poçtun, şifrə isə qeydiyyatın sahibini təsdiqləyir. Təkcə link kifayət deyil: başqasının ünvanı ilə qeydiyyatdan keçən şəxs
    /// ünvan sahibi linkə basanda öz şifrəsi ilə işləyən hesab alardı.
    /// </summary>
    public async Task<OperationResult> ConfirmEmailAsync(ConfirmEmailViewModel model)
    {
        var expired = OperationResult.Fail(_errors.InvalidToken().Description, nameof(model.Token));
        var user = await _users.FindByIdAsync(model.UserId.ToString());
        if (user is not { IsActive: true } || !TryDecode(model.Token, out var token)
            || !await _users.VerifyUserTokenAsync(user, _users.Options.Tokens.EmailConfirmationTokenProvider, UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, token)) return expired;
        if (await _users.IsLockedOutAsync(user)) return OperationResult.Fail(LockedOut, nameof(model.Password));
        if (!await _users.CheckPasswordAsync(user, model.Password!))
        {
            await _users.AccessFailedAsync(user);
            return OperationResult.Fail("Şifrə yanlışdır.", nameof(model.Password));
        }
        if (!(await _users.ConfirmEmailAsync(user, token)).Succeeded) return expired;
        await _users.UpdateSecurityStampAsync(user); // link bir dəfə işləyir
        await _users.ResetAccessFailedCountAsync(user);
        await _signIn.SignInAsync(user, isPersistent: true);
        await _guestData.MoveToAccountAsync(user.Id);
        return OperationResult.Success;
    }

    /// <summary>Heç vaxt təsdiqlənməyən qeydiyyatlar: ünvan və telefon boş yerə saxlanmır. Belə hesaba giriş olmayıb, sifarişi yoxdur.</summary>
    public static Task<int> DeleteUnconfirmedAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var before = DateTime.UtcNow.AddDays(-7);
        return db.Database.ExecuteSqlInterpolatedAsync($@"
DELETE FROM ""AspNetUsers"" u WHERE NOT u.""EmailConfirmed"" AND u.""IsActive"" AND u.""CreatedAt"" < {before}
AND NOT EXISTS (SELECT 1 FROM ""Orders"" o WHERE o.""UserId"" = u.""Id"")", cancellationToken);
    }

    /// <summary>form boşdursa (səhifə ilk dəfə açılır), hesabdakı məlumatlar yazılır.</summary>
    public async Task<ProfilePageViewModel> GetProfileAsync(Guid userId, ProfileViewModel? form, CancellationToken cancellationToken)
    {
        var user = await _db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, cancellationToken);
        if (form == null)
        {
            var (first, last) = user.SplitName();
            form = new ProfileViewModel { FirstName = first, LastName = last, PhoneNumber = user.PhoneNumber, City = user.City, Address = user.Address };
        }
        return new ProfilePageViewModel(form, user.Email!, await Cities.OrderBy(c => c.DeliveryMethod.DisplayOrder).ThenBy(c => c.DeliveryMethodId).ThenBy(c => c.DisplayOrder).ThenBy(c => c.Name).Select(c => c.Name).ToListAsync(cancellationToken));
    }

    public async Task<OperationResult> UpdateProfileAsync(Guid userId, ProfileViewModel form)
    {
        if (!string.IsNullOrEmpty(form.City) && !await Cities.AnyAsync(c => c.Name == form.City)) return OperationResult.Fail("Şəhəri siyahıdan seçin.", nameof(form.City));
        var user = (await _users.FindByIdAsync(userId.ToString()))!;
        user.FullName = $"{form.FirstName!.Trim()} {form.LastName!.Trim()}";
        user.PhoneNumber = PhoneNumbers.Normalize(form.PhoneNumber);
        user.City = string.IsNullOrEmpty(form.City) ? null : form.City;
        user.Address = string.IsNullOrWhiteSpace(form.Address) ? null : form.Address.Trim();
        var result = await _users.UpdateAsync(user);
        return result.Succeeded ? OperationResult.Success : OperationResult.Fail(result.Errors.First().Description);
    }

    private IQueryable<DeliveryCity> Cities => _db.DeliveryCities.Where(c => c.IsActive && c.DeliveryMethod.IsActive);

    /// <summary>Cari şifrənin səhv cəhdləri girişdəki kimi sayılır: açıq qalmış sessiyadan şifrəni tapmaq olmur. Digər sessiyalar bağlanır.</summary>
    public async Task<OperationResult> ChangePasswordAsync(Guid userId, ChangePasswordViewModel model)
    {
        var user = (await _users.FindByIdAsync(userId.ToString()))!;
        if (await _users.IsLockedOutAsync(user)) return OperationResult.Fail(LockedOut, nameof(model.CurrentPassword));
        if (!await _users.CheckPasswordAsync(user, model.CurrentPassword!))
        {
            await _users.AccessFailedAsync(user);
            return OperationResult.Fail("Cari şifrə yanlışdır.", nameof(model.CurrentPassword));
        }
        var result = await _users.ChangePasswordAsync(user, model.CurrentPassword!, model.Password!);
        if (!result.Succeeded) return OperationResult.Fail(result.Errors.First().Description, nameof(model.Password));
        await _users.ResetAccessFailedCountAsync(user);
        await _signIn.RefreshSignInAsync(user);
        return OperationResult.Success;
    }

    public Task LogoutAsync() => _signIn.SignOutAsync();

    /// <summary>Hesab yoxdursa da çağırana bildirilmir.</summary>
    public async Task RequestPasswordResetAsync(string email)
    {
        var user = await _users.FindByEmailAsync(email.Trim());
        // Hədd keçiləndə də cavab eynidir: başqasının poçtunu məktubla doldurmaq olmasın
        if (user is not { IsActive: true } || !_limiter.TryAcquire(AttemptKind.PasswordReset, user.Id.ToString()))
        {
            _emails.AddDecoy(_db);
            await _db.SaveChangesAsync();
            _emails.Wake();
            return;
        }

        if (BaseUrl("şifrə bərpası") is not { } baseUrl) return;
        var link = HtmlEncoder.Default.Encode($"{baseUrl}/hesab/yeni-sifre?userId={user.Id}&token={Encode(await _users.GeneratePasswordResetTokenAsync(user))}");
        _emails.Add(_db, new EmailMessage(user.Email!, "Şifrənin bərpası",
            $"<p>Salam.</p><p>Yeni şifrə təyin etmək üçün <a href=\"{link}\">bu linkə keçin</a>. Link 2 saat etibarlıdır.</p>" +
            "<p>Bunu siz istəməmisinizsə, məktubu nəzərə almayın, şifrəniz dəyişməyib.</p>"));
        await _db.SaveChangesAsync();
        _emails.Wake();
    }

    public async Task<IdentityResult> ResetPasswordAsync(ResetPasswordViewModel model)
    {
        var user = await _users.FindByIdAsync(model.UserId.ToString());
        if (user is not { IsActive: true } || !TryDecode(model.Token, out var token)) return IdentityResult.Failed(_errors.InvalidToken());

        var result = await _users.ResetPasswordAsync(user, token, model.Password!);
        if (!result.Succeeded) return result;
        // Link poçta gəlib, deməli ünvan onundur. Səhv cəhdlərə görə bağlanmış hesabın sahibi də yeni şifrə ilə dərhal daxil ola bilsin
        user.EmailConfirmed = true;
        await _users.SetLockoutEndDateAsync(user, null);
        return result;
    }

    /// <summary>Linkin ünvanı sorğunun Host başlığından götürülmür, çünki onu göndərən dəyişə bilər.</summary>
    private string? BaseUrl(string feature)
    {
        var baseUrl = _configuration["Site:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(baseUrl)) return baseUrl.TrimEnd('/');
        _logger.LogError("Site:BaseUrl təyin edilməyib, {Feature} məktubu göndərilmədi.", feature);
        return null;
    }

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static bool TryDecode(string? value, out string token)
    {
        token = "";
        if (string.IsNullOrEmpty(value)) return false;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(value));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
