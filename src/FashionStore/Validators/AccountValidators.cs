using FashionStore.Extensions;
using FashionStore.Models.ViewModels;
using FluentValidation;

namespace FashionStore.Validators;

// Mətnlər və qaydalar forms.js ilə eynidir: brauzer yoxlaması keçilsə də nəticə dəyişmir.
internal static class AccountRules
{
    public static IRuleBuilderOptions<T, string?> StoreEmail<T>(this IRuleBuilder<T, string?> rule) => rule
        .NotEmpty().WithMessage("Bu sahəni doldurun.")
        .MaximumLength(256).WithMessage("E-poçt çox uzundur.")
        .Matches(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$").WithMessage("E-poçtu düzgün yazın, məsələn: ad@mail.az");

    public static IRuleBuilderOptions<T, string?> PersonName<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(name => name?.Trim().Length >= 2).WithMessage("Ən azı 2 hərf yazın.")
        .MaximumLength(60).WithMessage("Ən çoxu 60 simvol yazın.");

    public static IRuleBuilderOptions<T, string?> NewPassword<T>(this IRuleBuilder<T, string?> rule) => rule
        .NotEmpty().WithMessage("Bu sahəni doldurun.")
        .MinimumLength(8).WithMessage("Şifrə ən azı 8 simvol olmalıdır.")
        .MaximumLength(128).WithMessage("Şifrə ən çoxu 128 simvol ola bilər.");
}

public class LoginValidator : AbstractValidator<LoginViewModel>
{
    public LoginValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Email).StoreEmail();
        RuleFor(m => m.Password).NotEmpty().WithMessage("Bu sahəni doldurun.").MaximumLength(128).WithMessage("Şifrə ən çoxu 128 simvol ola bilər.");
    }
}

public class RegisterValidator : AbstractValidator<RegisterViewModel>
{
    public RegisterValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.FirstName).PersonName();
        RuleFor(m => m.LastName).PersonName();
        RuleFor(m => m.Email).StoreEmail();
        RuleFor(m => m.PhoneNumber).Must(p => PhoneNumbers.Normalize(p) != null)
            .WithMessage("Nömrəni düzgün yazın, məsələn: +994 50 123 45 67");
        RuleFor(m => m.Password).NewPassword();
        RuleFor(m => m.ConfirmPassword).Equal(m => m.Password).WithMessage("Şifrələr eyni deyil.");
    }
}

public class ConfirmEmailValidator : AbstractValidator<ConfirmEmailViewModel>
{
    public ConfirmEmailValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Password).NotEmpty().WithMessage("Bu sahəni doldurun.").MaximumLength(128).WithMessage("Şifrə ən çoxu 128 simvol ola bilər.");
    }
}

public class ForgotPasswordValidator : AbstractValidator<ForgotPasswordViewModel>
{
    public ForgotPasswordValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Email).StoreEmail();
    }
}

public class ResetPasswordValidator : AbstractValidator<ResetPasswordViewModel>
{
    public ResetPasswordValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Password).NewPassword();
        RuleFor(m => m.ConfirmPassword).Equal(m => m.Password).WithMessage("Şifrələr eyni deyil.");
    }
}

public class ProfileValidator : AbstractValidator<ProfileViewModel>
{
    public ProfileValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.FirstName).PersonName();
        RuleFor(m => m.LastName).PersonName();
        RuleFor(m => m.PhoneNumber).Must(p => PhoneNumbers.Normalize(p) != null).WithMessage("Nömrəni düzgün yazın, məsələn: +994 50 123 45 67");
        RuleFor(m => m.Address).Must(a => a!.Trim().Length >= 8).When(m => !string.IsNullOrWhiteSpace(m.Address), ApplyConditionTo.CurrentValidator).WithMessage("Küçə, bina və mənzili yazın.")
            .MaximumLength(300).WithMessage("Ən çoxu 300 simvol yazın.");
    }
}

public class ChangePasswordValidator : AbstractValidator<ChangePasswordViewModel>
{
    public ChangePasswordValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.CurrentPassword).NotEmpty().WithMessage("Bu sahəni doldurun.").MaximumLength(128).WithMessage("Şifrə ən çoxu 128 simvol ola bilər.");
        RuleFor(m => m.Password).NewPassword().NotEqual(m => m.CurrentPassword).WithMessage("Yeni şifrə cari şifrədən fərqli olmalıdır.");
        RuleFor(m => m.ConfirmPassword).Equal(m => m.Password).WithMessage("Şifrələr eyni deyil.");
    }
}

public class ReviewFormValidator : AbstractValidator<ReviewForm>
{
    public ReviewFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Rating).NotNull().WithMessage("Qiyməti seçin.").InclusiveBetween(1, 5).WithMessage("Qiyməti seçin.");
        RuleFor(m => m.Comment).MaximumLength(2000).WithMessage("Rəy ən çoxu 2000 simvol ola bilər.")
            .Must(c => c == null || !c.Any(x => char.IsControl(x) && x is not ('\r' or '\n' or '\t'))).WithMessage("Rəydə icazəsiz simvol var.");
    }
}
