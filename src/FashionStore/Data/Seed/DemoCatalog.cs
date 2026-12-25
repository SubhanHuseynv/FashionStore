using System.Text.Json;

namespace FashionStore.Data.Seed;

public record DemoCategory(string Key, string Name);
public record DemoColor(string Key, string Name, string Hex);
public record DemoProduct(string Key, string Name, string Slug, string Category, string Gender, decimal Price, decimal? OldPrice,
    bool IsNew, bool IsFeatured, string Description, List<string> Sizes, List<string> Colors, List<string> Images);

/// <summary>demo-catalog.json faylının məzmunu.</summary>
public record DemoCatalog(List<DemoCategory> Categories, List<DemoColor> Colors, List<string> Sizes, List<DemoProduct> Products)
{
    public static DemoCatalog Load()
    {
        using var stream = typeof(DemoCatalog).Assembly.GetManifestResourceStream("demo-catalog.json")
            ?? throw new InvalidOperationException("demo-catalog.json layihəyə daxil edilməyib.");
        return JsonSerializer.Deserialize<DemoCatalog>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}
