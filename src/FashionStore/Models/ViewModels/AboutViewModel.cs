namespace FashionStore.Models.ViewModels;

public record AboutPhoto(string Url, string Alt);

public record AboutSection(string? Title, string? Text);

public record AboutViewModel(string Lead, IReadOnlyList<AboutSection> Sections, AboutPhoto Main, AboutPhoto Left, AboutPhoto Right);
