using FashionStore.Models.Enums;

namespace FashionStore.Models.ViewModels;

public class ReviewForm
{
    public int? Rating { get; set; }
    public string? Comment { get; set; }
}

/// <summary>Müştəri rəyi hansı halda yaza bilər.</summary>
public enum ReviewAccess { SignedOut, NotBought, Allowed }

public record ReviewRow(string Author, int Rating, string? Comment, DateTime CreatedAt);
public record OwnReview(int Rating, string? Comment, ReviewStatus Status);

public record ReviewSection(double Average, PagedList<ReviewRow> Reviews, ReviewAccess Access, OwnReview? Own, ReviewForm Form)
{
    public string AverageText => Average.ToString("0.0").Replace('.', ',');
}
