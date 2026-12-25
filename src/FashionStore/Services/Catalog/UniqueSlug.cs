using FashionStore.Extensions;

namespace FashionStore.Services.Catalog;

internal static class UniqueSlug
{
    private const int MaxLength = 100;

    /// <summary>
    /// Admin slug yazıbsa olduğu kimi istifadə olunur və tutulubsa xəta verilir; boşdursa addan yaradılır, lazım olanda sonuna rəqəm əlavə edilir.
    /// </summary>
    public static async Task<(string? Slug, OperationResult Result)> ResolveAsync(string? typed, string name, Func<string, Task<bool>> isTaken)
    {
        var isTyped = !string.IsNullOrWhiteSpace(typed);
        var slug = SlugHelper.Create(isTyped ? typed! : name);
        if (slug.Length > MaxLength) slug = slug[..MaxLength].TrimEnd('-');
        if (slug.Length == 0) return (null, OperationResult.Fail("Ünvanda ən azı bir hərf və ya rəqəm olmalıdır.", "Slug"));
        if (!await isTaken(slug)) return (slug, OperationResult.Success);
        if (isTyped) return (null, Taken);

        for (var number = 2; ; number++)
            if (!await isTaken($"{slug}-{number}")) return ($"{slug}-{number}", OperationResult.Success);
    }

    public static OperationResult Taken => OperationResult.Fail("Bu ünvan artıq istifadə olunur.", "Slug");
}
