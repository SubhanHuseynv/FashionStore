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

    public async Task<IdentityResult> RegisterAsync(RegisterViewModel model)
    {
        var email = model.Email!.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = $"{model.FirstName!.Trim()} {model.LastName!.Trim()}",
            PhoneNumber = PhoneNumbers.Normalize(model.PhoneNumber),
            CreatedAt = DateTime.UtcNow
        };

        await using (var transaction = await _db.Database.BeginTransactionAsync())
        {
            try
            {
                var created = await _users.CreateAsync(user, model.Password!);
                if (!created.Succeeded) return created;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // İki eyni qeydiyyat paralel göndərilib: ikincini bazadakı unikal indeks saxlayır
                return IdentityResult.Failed(_errors.DuplicateEmail(email));
            }
            var role = await _users.AddToRoleAsync(user, Roles.Customer);
            if (!role.Succeeded) return role;
            await transaction.CommitAsync();
        }

        await _signIn.SignInAsync(user, isPersistent: true);
        await _guestData.MoveToAccountAsync(user.Id);
        return IdentityResult.Success;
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
        var user = await _users.FindByIdAsync(userId.ToString());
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
        var user = await _users.FindByIdAsync(userId.ToString());
        if (await _users.IsLockedOutAsync(user)) return OperationResult.Fail("Çox sayda səhv cəhd oldu. 15 dəqiqə sonra yenidən yoxlayın.", nameof(model.CurrentPassword));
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

        // Ünvan sorğunun Host başlığından götürülmür, çünki onu göndərən dəyişə bilər
        var baseUrl = _configuration["Site:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            _logger.LogError("Site:BaseUrl təyin edilməyib, şifrə bərpası məktubu göndərilmədi.");
            return;
        }
        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await _users.GeneratePasswordResetTokenAsync(user)));
        var link = HtmlEncoder.Default.Encode($"{baseUrl.TrimEnd('/')}/hesab/yeni-sifre?userId={user.Id}&token={token}");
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
        // Səhv cəhdlərə görə bağlanmış hesabın sahibi yeni şifrə ilə dərhal daxil ola bilsin
        if (result.Succeeded) await _users.SetLockoutEndDateAsync(user, null);
        return result;
    }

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
