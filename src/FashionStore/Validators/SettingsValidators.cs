using System.Text.RegularExpressions;
using FashionStore.Areas.Admin.Models;
using FashionStore.Extensions;
using FluentValidation;

namespace FashionStore.Validators;

public static class SettingsRules
{
    public static IRuleBuilderOptions<T, decimal?> Money<T>(this IRuleBuilder<T, decimal?> rule) => rule
        .InclusiveBetween(0, CatalogRules.MaxPrice).WithMessage($"Məbləğ 0 ilə {CatalogRules.MaxPrice:0} arasında olmalıdır.")
        .Must(CatalogRules.IsMoney).WithMessage("Qəpik iki rəqəmdən çox ola bilməz.");

    // Rəng səhifədə <style> daxilinə yazılır, ona görə yalnız #rrggbb
    public static bool IsColor(string? value) => value != null && Regex.IsMatch(value, "^#[0-9a-fA-F]{6}\\z");

    /// <summary>Sayt daxilində yol və ya https ünvanı. javascript:, data: və //başqa-sayt qəbul olunmur.</summary>
    public static bool IsSafeLink(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        value = value.Trim();
        if (value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\')) return false;
        return value[0] == '/' ? !value.StartsWith("//") : IsHttps(value);
    }

    public static bool IsHttps(string? value) => string.IsNullOrWhiteSpace(value)
        || (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0);
}

public class SettingsFormValidator : AbstractValidator<SettingsForm>
{
    private const string Unreadable = "Bu rənglə yazı çətin oxunur. Daha tünd rəng seçin.";

    public SettingsFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.StoreName).Text(100);
        RuleFor(m => m.ContactEmail).StoreEmail().When(m => !string.IsNullOrWhiteSpace(m.ContactEmail));
        RuleFor(m => m.PhoneNumber).Matches(@"^\+?[0-9 ()\-]{5,25}\z").When(m => !string.IsNullOrWhiteSpace(m.PhoneNumber)).WithMessage("Nömrəni düzgün yazın.");
        RuleFor(m => m.Address).OptionalText(300);
        RuleFor(m => m.WorkingHours).OptionalText(200);
        RuleFor(m => m.InstagramUrl).OptionalText(300).Must(SettingsRules.IsHttps).WithMessage("Ünvan https:// ilə başlamalıdır.");
        RuleFor(m => m.FreeDeliveryThreshold).Money();
        RuleFor(m => m.Currency).Must(c => c == null || SettingsForm.Currencies.Contains(c)).WithMessage("Valyutanı siyahıdan seçin.");
        RuleFor(m => m.ReturnPeriodDays).NotNull().WithMessage("Günü yazın.").InclusiveBetween(0, 365).WithMessage("0 ilə 365 arasında yazın.");
        RuleFor(m => m.LowStockThreshold).NotNull().WithMessage("Sayı yazın.").InclusiveBetween(0, 1000).WithMessage("0 ilə 1000 arasında yazın.");
        // Yazı rəngi ağ fonda və ikinci rəngin üzərində, endirim rəngi ağ fonda oxunmalıdır (WCAG AA)
        RuleFor(m => m.PrimaryColor).Must(SettingsRules.IsColor).WithMessage("Rəngi seçin.")
            .Must(c => ColorContrast.Ratio(c!, "#ffffff") >= 4.5).WithMessage(Unreadable);
        RuleFor(m => m.SaleColor).Must(SettingsRules.IsColor).WithMessage("Rəngi seçin.")
            .Must(c => ColorContrast.Ratio(c!, "#ffffff") >= 4.5).WithMessage(Unreadable);
        RuleFor(m => m.SecondaryColor).Must(SettingsRules.IsColor).WithMessage("Rəngi seçin.")
            .Must((m, c) => !SettingsRules.IsColor(m.PrimaryColor) || ColorContrast.Ratio(c!, m.PrimaryColor!) >= 4.5).WithMessage("Bu fonda yazı çətin oxunur. Daha açıq rəng seçin.");
        RuleFor(m => m.MetaTitle).OptionalText(70);
        RuleFor(m => m.MetaDescription).OptionalText(170);
    }
}

public class DeliveryFormValidator : AbstractValidator<DeliveryForm>
{
    public DeliveryFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).Text(100);
        RuleFor(m => m.Description).OptionalText(200);
        RuleFor(m => m.Price).NotNull().WithMessage("Haqqı yazın. Pulsuzdursa 0 yazın.").Money();
        RuleFor(m => m.DisplayOrder).Order();
        RuleFor(m => m.Cities).Must((m, _) => m.CityNames.Count > 0).WithMessage("Ən azı bir şəhər yazın.")
            .Must((m, _) => m.CityNames.Count <= 300).WithMessage("Ən çoxu 300 şəhər yazın.")
            .Must((m, _) => m.CityNames.All(c => c.Length is >= 2 and <= 60)).WithMessage("Hər sətirdə 2–60 simvolluq bir şəhər adı olmalıdır.");
    }
}

public class AboutFormValidator : AbstractValidator<AboutForm>
{
    public AboutFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Lead).Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Bu sahəni doldurun.").OptionalText(600);
        RuleFor(m => m.Title1).OptionalText(80);
        RuleFor(m => m.Text1).OptionalText(1000);
        RuleFor(m => m.Title2).OptionalText(80);
        RuleFor(m => m.Text2).OptionalText(1000);
        RuleFor(m => m.Title3).OptionalText(80);
        RuleFor(m => m.Text3).OptionalText(1000);
        RuleFor(m => m.MainImage.Alt).OptionalText(300);
        RuleFor(m => m.LeftImage.Alt).OptionalText(300);
        RuleFor(m => m.RightImage.Alt).OptionalText(300);
    }
}
