using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;

namespace FashionStore.Areas.Admin.Models;

/// <summary>Version rəyin yazılma vaxtıdır: müştəri mətni arada dəyişibsə, admin oxumadığı mətni təsdiqləyə bilmir.</summary>
public class ReviewDecision
{
    public bool Approve { get; set; }
    public long Version { get; set; }
}

public record ReviewListViewModel(ReviewStatus Status, IReadOnlyDictionary<ReviewStatus, int> Counts, PagedList<AdminReviewRow> Rows);
public record AdminReviewRow(int Id, string ProductName, string ProductSlug, string Author, string Email, int Rating, string? Comment, DateTime CreatedAt);
