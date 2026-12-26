using Microsoft.AspNetCore.Identity;

namespace FashionStore.Services;

public class StoreIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "E-poçtu düzgün yazın, məsələn: ad@mail.az" };

    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Şifrə ən azı {length} simvol olmalıdır." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"Şifrədə ən azı {uniqueChars} fərqli simvol olmalıdır." };

    public override IdentityError InvalidToken() =>
        new() { Code = nameof(InvalidToken), Description = "Linkin vaxtı keçib və ya artıq istifadə olunub." };
}
