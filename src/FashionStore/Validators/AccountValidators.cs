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
