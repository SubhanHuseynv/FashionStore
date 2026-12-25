using FashionStore.Areas.Admin.Models;

namespace FashionStore.Tests;

public class ReportPeriodTests
{
    private static readonly DateTime Today = new(2026, 12, 25);

    private static ReportPeriod Create(int? days, string? from = null, string? to = null) =>
        ReportPeriod.Create(days, from == null ? null : DateTime.Parse(from), to == null ? null : DateTime.Parse(to), Today);

    [Theory]
    [InlineData(7, 7)]
    [InlineData(null, 30)]
    [InlineData(5000, 30)]
    public void Preset_includes_today(int? days, int expected)
    {
        var period = Create(days);
        Assert.Equal(expected, period.Days);
        Assert.Equal(Today, period.To);
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-10", "2026-12-01", "2026-12-10")]
    [InlineData("2026-12-10", "2026-12-01", "2026-12-01", "2026-12-10")] // tərsinə yazılıb
    [InlineData("2026-12-20", "2030-01-01", "2026-12-20", "2026-12-25")] // gələcək
    [InlineData("1900-01-01", "2026-12-25", "2025-12-25", "2026-12-25")] // həddən uzun
    [InlineData(null, "2026-12-05", "2026-12-05", "2026-12-05")]
    public void Custom_range_is_normalized(string? from, string? to, string expectedFrom, string expectedTo)
    {
        var period = Create(null, from, to);
        Assert.Equal(DateTime.Parse(expectedFrom), period.From);
        Assert.Equal(DateTime.Parse(expectedTo), period.To);
        Assert.Null(period.PresetDays);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 1)]
    [InlineData(7, 2)]
    [InlineData(1234.5, 500)]
    public void Chart_scale_covers_the_maximum_with_round_steps(double max, int step)
    {
        var chart = new BarChart("x", "x", "x", new[] { new BarChartPoint("a", (decimal)max, "") });
        Assert.Equal(step, chart.TickStep);
        Assert.True(chart.Top >= (decimal)max && chart.Top <= step * 4);
    }
}
