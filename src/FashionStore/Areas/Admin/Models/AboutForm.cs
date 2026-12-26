using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FashionStore.Areas.Admin.Models;

public class AboutForm
{
    public string? Lead { get; set; }
    public string? Title1 { get; set; }
    public string? Text1 { get; set; }
    public string? Title2 { get; set; }
    public string? Text2 { get; set; }
    public string? Title3 { get; set; }
    public string? Text3 { get; set; }
    public AboutImageForm MainImage { get; set; } = new();
    public AboutImageForm LeftImage { get; set; } = new();
    public AboutImageForm RightImage { get; set; } = new();
}

public class AboutImageForm
{
    public IFormFile? File { get; set; }
    /// <summary>Dizaynın hazır şəklinə qayıt.</summary>
    public bool Restore { get; set; }
    public string? Alt { get; set; }

    [BindNever] public string? Url { get; set; }
    [BindNever] public bool IsOriginal { get; set; }
}
