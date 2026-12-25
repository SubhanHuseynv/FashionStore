namespace FashionStore.Areas.Admin.Models;

/// <summary>Bir ölçülü sütun qrafiki (_BarChart.cshtml).</summary>
public record BarChart(string Id, string Title, string ValueHeader, IReadOnlyList<BarChartPoint> Points)
{
    /// <summary>Şkalanın addımı: 1, 2 və ya 5-in onluq mislləri, ən çoxu 5 xətt.</summary>
    public decimal TickStep
    {
        get
        {
            var max = Points.Count == 0 ? 0 : Points.Max(p => p.Value);
            decimal step = 1;
            while (true)
            {
                foreach (var factor in new[] { 1, 2, 5 })
                    if (step * factor * 4 >= max) return step * factor;
                step *= 10;
            }
        }
    }

    public decimal Top
    {
        get
        {
            var max = Points.Count == 0 ? 0 : Points.Max(p => p.Value);
            return Math.Max(1, Math.Ceiling(max / TickStep)) * TickStep;
        }
    }
}

public record BarChartPoint(string Label, decimal Value, string Text);
