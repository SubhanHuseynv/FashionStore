namespace FashionStore.Areas.Admin.Models;

/// <summary>Hesabat dövrü: Bakı vaxtı ilə hər iki gün daxildir. URL-dən gələn səhv dəyərlər düzgün aralığa gətirilir.</summary>
public record ReportPeriod(DateTime From, DateTime To, int? PresetDays)
{
    public const int MaxDays = 366;
    public static readonly int[] Presets = { 7, 30, 90 };

    public int Days => (To - From).Days + 1;

    public static ReportPeriod Create(int? days, DateTime? from, DateTime? to, DateTime today)
    {
        if (from == null && to == null)
        {
            var preset = days is { } value && Presets.Contains(value) ? value : 30;
            return new ReportPeriod(today.AddDays(1 - preset), today, preset);
        }

        var end = Min((to ?? today).Date, today);
        var start = Min((from ?? end).Date, today);
        if (start > end) (start, end) = (end, start);
        if ((end - start).Days >= MaxDays) start = end.AddDays(1 - MaxDays);
        return new ReportPeriod(start, end, null);
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
