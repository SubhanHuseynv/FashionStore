namespace FashionStore.Extensions;

/// <summary>Bazada vaxt UTC-dir; hesabat günləri və ekrandakı tarixlər Bakı vaxtı ilədir.</summary>
public static class StoreClock
{
    public const string TimeZoneId = "Asia/Baku";
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static DateTime Today => ToLocal(DateTime.UtcNow).Date;

    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);

    public static DateTime ToUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);
}
