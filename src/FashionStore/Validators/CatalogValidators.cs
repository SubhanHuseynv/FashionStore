using FashionStore.Areas.Admin.Models;
using FashionStore.Services.Catalog;
using FluentValidation;

namespace FashionStore.Validators;

// Uzunluqlar bazadakı sütunlardan böyük deyil.
internal static class CatalogRules
{
    public const decimal MaxPrice = 100_000;

    public static IRuleBuilderOptions<T, string?> Text<T>(this IRuleBuilder<T, string?> rule, int maxLength) => rule
        .NotEmpty().WithMessage("Bu sahəni doldurun.")
        .MaximumLength(maxLength).WithMessage($"Ən çoxu {maxLength} simvol yazın.");

    public static IRuleBuilderOptions<T, string?> OptionalText<T>(this IRuleBuilder<T, string?> rule, int maxLength) => rule
        .MaximumLength(maxLength).WithMessage($"Ən çoxu {maxLength} simvol yazın.");

    public static IRuleBuilderOptions<T, int?> Order<T>(this IRuleBuilder<T, int?> rule) => rule
        .InclusiveBetween(0, 10_000).WithMessage("Sıra 0 ilə 10000 arasında olmalıdır.");

    public static bool IsMoney(decimal? value) => value == null || decimal.Round(value.Value, 2) == value;
}

public class ProductFormValidator : AbstractValidator<ProductForm>
{
    public ProductFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).Text(200);
        RuleFor(m => m.Slug).OptionalText(200);
        RuleFor(m => m.Description).Text(4000);
        RuleFor(m => m.Price)
            .NotNull().WithMessage("Qiyməti yazın.")
            .GreaterThan(0).WithMessage("Qiymət sıfırdan böyük olmalıdır.")
            .LessThanOrEqualTo(CatalogRules.MaxPrice).WithMessage("Qiymət çox böyükdür.")
            .Must(CatalogRules.IsMoney).WithMessage("Qəpik iki rəqəmdən çox ola bilməz.");
        RuleFor(m => m.OldPrice)
            .Must((m, old) => old == null || old > m.Price).WithMessage("Köhnə qiymət satış qiymətindən böyük olmalıdır.")
            .LessThanOrEqualTo(CatalogRules.MaxPrice).WithMessage("Qiymət çox böyükdür.")
            .Must(CatalogRules.IsMoney).WithMessage("Qəpik iki rəqəmdən çox ola bilməz.");
        RuleFor(m => m.CategoryId).NotNull().WithMessage("Kateqoriya seçin.");
        RuleFor(m => m.Gender).NotNull().WithMessage("Bölmə seçin.").IsInEnum().WithMessage("Bölmə seçin.");
    }
}

public class ProductImageFormValidator : AbstractValidator<ProductImageForm>
{
    public ProductImageFormValidator() => RuleFor(m => m.AltText).OptionalText(300);
}

public class NewVariantsFormValidator : AbstractValidator<NewVariantsForm>
{
    public NewVariantsFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.ColorId).NotNull().WithMessage("Rəng seçin.");
        RuleFor(m => m.SizeIds).NotEmpty().WithMessage("Ən azı bir ölçü seçin.");
        RuleFor(m => m.StockQuantity).NotNull().WithMessage("Stok sayını yazın.")
            .InclusiveBetween(0, StockService.MaxStock).WithMessage($"Stok 0 ilə {StockService.MaxStock} arasında olmalıdır.");
    }
}

public class VariantFormValidator : AbstractValidator<VariantForm>
{
    public VariantFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Sku).NotEmpty().WithMessage("SKU yazın.").MaximumLength(60).WithMessage("SKU ən çoxu 60 simvol ola bilər.")
            .Matches("^[A-Za-z0-9._/-]+\\z").WithMessage("SKU-da yalnız latın hərfləri, rəqəm və - . _ / ola bilər.");
    }
}

public class StockFormValidator : AbstractValidator<StockForm>
{
    public StockFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Quantity).NotNull().WithMessage("Sayı yazın.")
            .InclusiveBetween(1, StockService.MaxStock).WithMessage($"Say 1 ilə {StockService.MaxStock} arasında olmalıdır.");
        RuleFor(m => m.Note).OptionalText(300);
        RuleFor(m => m.Note).NotEmpty().When(m => m.IsDecrease).WithMessage("Azaltmanın səbəbini yazın.");
    }
}

public class CategoryFormValidator : AbstractValidator<CategoryForm>
{
    public CategoryFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).Text(100);
        RuleFor(m => m.Slug).OptionalText(100);
        RuleFor(m => m.Description).OptionalText(1000);
        RuleFor(m => m.DisplayOrder).Order();
    }
}

public class ColorFormValidator : AbstractValidator<ColorForm>
{
    public ColorFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).Text(30);
        RuleFor(m => m.HexCode).Must(h => h != null && System.Text.RegularExpressions.Regex.IsMatch(h, "^#[0-9a-fA-F]{6}\\z")).WithMessage("Rəngi seçin.");
        RuleFor(m => m.DisplayOrder).Order();
    }
}

public class SizeFormValidator : AbstractValidator<SizeForm>
{
    public SizeFormValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(m => m.Name).Text(10);
        RuleFor(m => m.DisplayOrder).Order();
    }
}
