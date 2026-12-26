using FashionStore.Models.ViewModels;
using FashionStore.Services;
using FluentValidation;

namespace FashionStore.Validators;

public class ContactFormValidator : AbstractValidator<ContactForm>
{
    public ContactFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).PersonName().Must(n => !n!.Any(char.IsControl)).WithMessage("Adda icazəsiz simvol var.");
        RuleFor(m => m.Email).StoreEmail().Must(e => !e!.Any(char.IsControl)).WithMessage("E-poçtu düzgün yazın, məsələn: ad@mail.az");
        RuleFor(m => m.Message).Must(m => InboxService.Normalize(m).Length >= 10).WithMessage("Mesajı bir az ətraflı yazın (ən azı 10 simvol).")
            .Must(m => InboxService.Normalize(m).Length <= InboxService.MaxMessageLength).WithMessage($"Mesaj ən çoxu {InboxService.MaxMessageLength} simvol ola bilər.")
            .Must(m => !m!.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'))).WithMessage("Mesajda icazəsiz simvol var.");
    }
}

public class NewsletterFormValidator : AbstractValidator<NewsletterForm>
{
    public NewsletterFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Email).StoreEmail().Must(e => !e!.Any(char.IsControl)).WithMessage("E-poçtu düzgün yazın, məsələn: ad@mail.az");
    }
}
