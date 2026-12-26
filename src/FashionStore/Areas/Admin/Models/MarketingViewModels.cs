using FashionStore.Models.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FashionStore.Areas.Admin.Models;

public enum ScheduleState { Active, Planned, Ended, Stopped }

public static class Schedule
{
    public static ScheduleState State(bool isActive, DateTime? startsAt, DateTime? endsAt, DateTime now) =>
        endsAt <= now ? ScheduleState.Ended : !isActive ? ScheduleState.Stopped : startsAt > now ? ScheduleState.Planned : ScheduleState.Active;

    public static string Name(this ScheduleState state) => state switch
    {
        ScheduleState.Active => "Aktiv", ScheduleState.Planned => "Planlaşdırılıb", ScheduleState.Ended => "Bitib", _ => "Dayandırılıb"
    };

    /// <summary>admin.css-dəki status rəngi.</summary>
    public static string Style(this ScheduleState state) => state switch
    {
        ScheduleState.Active => "delivered", ScheduleState.Planned => "confirmed", ScheduleState.Ended => "ended", _ => "pending"
    };
}

public record CampaignRow(int Id, string Name, DiscountType DiscountType, decimal DiscountValue, DateTime StartsAt, DateTime EndsAt, bool IsActive, int ProductCount);
public record CampaignProductOption(int Id, string Name, string Category, Gender Gender, decimal Price, decimal? OldPrice, bool IsActive);

/// <summary>Tarixlər Bakı vaxtı ilədir.</summary>
public class CampaignForm
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public DiscountType? DiscountType { get; set; }
    public decimal? DiscountValue { get; set; }
    public DateTime? StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public bool IsActive { get; set; } = true;
    public List<int> ProductIds { get; set; } = new();

    [BindNever] public IReadOnlyList<CampaignProductOption> Products { get; set; } = Array.Empty<CampaignProductOption>();
}

public record BannerRow(int Id, BannerPlacement Placement, string Title, string ImageUrl, int DisplayOrder, bool IsActive, DateTime? StartsAt, DateTime? EndsAt);

/// <summary>Tarixlər Bakı vaxtı ilədir.</summary>
public class BannerForm
{
    public int Id { get; set; }
    public BannerPlacement? Placement { get; set; }
    public string? Title { get; set; }
    public string? Subtitle { get; set; }
    public IFormFile? Image { get; set; }
    public string? AltText { get; set; }
    public string? LinkUrl { get; set; }
    public string? LinkText { get; set; }
    public int? DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }

    [BindNever] public string? ImageUrl { get; set; }
}
