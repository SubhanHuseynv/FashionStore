using FashionStore.Areas.Admin.Models;
using FashionStore.Extensions;
using FashionStore.Models.ViewModels;
using FashionStore.Services;
using FluentValidation;

namespace FashionStore.Validators;

public class CheckoutValidator : AbstractValidator<CheckoutForm>
{
    public CheckoutValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.FirstName).PersonName();
        RuleFor(m => m.LastName).PersonName();
        RuleFor(m => m.PhoneNumber).Must(p => PhoneNumbers.Normalize(p) != null).WithMessage("Nömrəni düzgün yazın, məsələn: +994 50 123 45 67");
        RuleFor(m => m.Email).StoreEmail().When(m => !string.IsNullOrWhiteSpace(m.Email));
        RuleFor(m => m.City).NotEmpty().WithMessage("Bu sahəni doldurun.");
        RuleFor(m => m.PostalCode).Matches(@"^\s*([Aa][Zz])?\s?\d{4}\s*$").When(m => !string.IsNullOrWhiteSpace(m.PostalCode)).WithMessage("İndeksi düzgün yazın, məsələn: AZ1000");
        RuleFor(m => m.Address).Must(a => a?.Trim().Length >= 8).WithMessage("Küçə, bina və mənzili yazın.").MaximumLength(300).WithMessage("Ən çoxu 300 simvol yazın.");
        RuleFor(m => m.Note).MaximumLength(200).WithMessage("Ən çoxu 200 simvol yazın.");
        RuleFor(m => m.Token).Must(SecretToken.IsValid).WithMessage("Formanın müddəti bitib. Səhifəni yeniləyin.");
    }
}

public class OrderStatusFormValidator : AbstractValidator<OrderStatusForm>
{
    public OrderStatusFormValidator()
    {
        RuleFor(m => m.Target).NotNull().WithMessage("Statusu seçin.");
        RuleFor(m => m.Reason).MaximumLength(500).WithMessage("Səbəb ən çoxu 500 simvol ola bilər.");
    }
}

public class OrderReturnFormValidator : AbstractValidator<OrderReturnForm>
{
    public OrderReturnFormValidator() => RuleFor(m => m.Reason).MaximumLength(500).WithMessage("Qeyd ən çoxu 500 simvol ola bilər.");
}

public class CustomerStatusFormValidator : AbstractValidator<CustomerStatusForm>
{
    public CustomerStatusFormValidator() => RuleFor(m => m.Reason).MaximumLength(500).WithMessage("Səbəb ən çoxu 500 simvol ola bilər.");
}
