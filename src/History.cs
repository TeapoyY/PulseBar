using System.Windows;
using System.Windows.Media;

namespace PulseBar;

// The latest samples are kept in memory only, including while the panel is closed.
internal sealed class History
{
    const int Capacity = 28;
    readonly Queue<Sample> samples = new(Capacity);
    public void Add(Sample data)
    {
        if (samples.Count == Capacity) samples.Dequeue();
        samples.Enqueue(data);
    }
    public void Clear() => samples.Clear();

    public (Geometry Trace, Geometry Area) Plot(int index)
    {
        var values = samples.Select(x => x.Values[index]).ToArray();
        int start = Array.FindLastIndex(values, x => !x.HasValue || !float.IsFinite(x.Value)) + 1;
        int n = values.Length - start;
        if (n < 2) return (Geometry.Empty, Geometry.Empty);

        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int j = start; j < values.Length; j++)
        {
            double v = values[j]!.Value;
            low = Math.Min(low, v);
            high = Math.Max(high, v);
        }
        // A minimum visible range keeps tiny deviations from looking like spikes.
        double span = Math.Max(high - low, index switch { 0 or 1 => 6, 4 or 5 => 2, 6 or 7 => 15, _ => 10 });
        double mid = (low + high) / 2;
        var points = new Point[n];
        for (int j = 0; j < n; j++)
            points[j] = new Point(1 + 76d * j / (n - 1), 12 - 18 * (values[start + j]!.Value - mid) / span);
        var trace = new StreamGeometry();
        var area = new StreamGeometry();
        using (var path = trace.Open())
        using (var fill = area.Open())
        {
            path.BeginFigure(points[0], false, false);
            fill.BeginFigure(new Point(1, 24), true, true);
            fill.LineTo(points[0], false, false);
            for (int j = 1; j < n; j++)
            {
                path.LineTo(points[j], true, false);
                fill.LineTo(points[j], false, false);
            }
            fill.LineTo(new Point(77, 24), false, false);
        }
        trace.Freeze();
        area.Freeze();
        return (trace, area);
    }
}
