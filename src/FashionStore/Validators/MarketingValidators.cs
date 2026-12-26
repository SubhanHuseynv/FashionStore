using FashionStore.Areas.Admin.Models;
using FashionStore.Models.Enums;
using FluentValidation;

namespace FashionStore.Validators;

internal static class MarketingRules
{
    public static IRuleBuilderOptions<T, DateTime?> StoreDate<T>(this IRuleBuilder<T, DateTime?> rule) => rule
        .Must(d => d == null || d.Value.Year is >= 2000 and <= 2100).WithMessage("Tarixi düzgün yazın.");
}

public class CampaignFormValidator : AbstractValidator<CampaignForm>
{
    public CampaignFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).Text(150);
        RuleFor(m => m.Description).OptionalText(500);
        RuleFor(m => m.DiscountType).NotNull().WithMessage("Endirimin növünü seçin.").IsInEnum().WithMessage("Endirimin növünü seçin.");
        RuleFor(m => m.DiscountValue).NotNull().WithMessage("Endirimi yazın.")
            .GreaterThan(0).WithMessage("Endirim sıfırdan böyük olmalıdır.")
            .Must((m, v) => m.DiscountType != DiscountType.Percentage || v <= 90).WithMessage("Faiz ən çoxu 90 ola bilər.")
            .LessThanOrEqualTo(CatalogRules.MaxPrice).WithMessage("Endirim çox böyükdür.")
            .Must(CatalogRules.IsMoney).WithMessage("Vergüldən sonra iki rəqəmdən çox ola bilməz.");
        RuleFor(m => m.StartsAt).NotNull().WithMessage("Başlama vaxtını yazın.").StoreDate();
        RuleFor(m => m.EndsAt).NotNull().WithMessage("Bitmə vaxtını yazın.").StoreDate()
            .Must((m, end) => m.StartsAt == null || end > m.StartsAt).WithMessage("Bitmə vaxtı başlamadan sonra olmalıdır.");
        RuleFor(m => m.ProductIds).NotEmpty().WithMessage("Ən azı bir məhsul seçin.");
    }
}

public class BannerFormValidator : AbstractValidator<BannerForm>
{
    public BannerFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Placement).NotNull().WithMessage("Yeri seçin.").IsInEnum().WithMessage("Yeri seçin.");
        RuleFor(m => m.Title).Text(100);
        RuleFor(m => m.Subtitle).OptionalText(250);
        RuleFor(m => m.AltText).OptionalText(300);
        RuleFor(m => m.LinkUrl).OptionalText(500).Must(SettingsRules.IsSafeLink).WithMessage("Saytdakı yolu (/magaza?sale=true) və ya https:// ünvanını yazın.");
        RuleFor(m => m.LinkText).OptionalText(40).Must((m, text) => string.IsNullOrWhiteSpace(text) || !string.IsNullOrWhiteSpace(m.LinkUrl)).WithMessage("Düymə üçün link də yazın.");
        RuleFor(m => m.DisplayOrder).Order();
        RuleFor(m => m.StartsAt).StoreDate();
        RuleFor(m => m.EndsAt).StoreDate().Must((m, end) => end == null || m.StartsAt == null || end > m.StartsAt).WithMessage("Bitmə vaxtı başlamadan sonra olmalıdır.");
    }
}
