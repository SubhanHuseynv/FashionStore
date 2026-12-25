using Microsoft.AspNetCore.Identity;

namespace FashionStore.Services;

public class StoreIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = "Bu e-poçtla hesab artıq var. Daxil olun və ya şifrəni bərpa edin." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = DuplicateEmail(userName).Description };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "E-poçtu düzgün yazın, məsələn: ad@mail.az" };

    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Şifrə ən azı {length} simvol olmalıdır." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"Şifrədə ən azı {uniqueChars} fərqli simvol olmalıdır." };

    public override IdentityError InvalidToken() =>
        new() { Code = nameof(InvalidToken), Description = "Linkin vaxtı keçib və ya artıq istifadə olunub." };
}
