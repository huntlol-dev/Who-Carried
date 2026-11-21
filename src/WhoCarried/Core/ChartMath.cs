namespace WhoCarried.Core;

public static class ChartMath
{
    public static int NiceCeiling(int value)
    {
        if (value <= 0) return 1;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        foreach (double step in new[] { 1, 2, 2.5, 5, 10 })
        {
            double candidate = step * magnitude;
            if (candidate >= value) return (int)Math.Ceiling(candidate);
        }
        return (int)Math.Ceiling(10 * magnitude);
    }

    public static int GridCeiling(int value, int lines = 4)
    {
        if (value <= lines) return lines;
        if (value < 20) return (value + lines - 1) / lines * lines;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        foreach (double step in new[] { 1, 1.2, 1.6, 2, 2.4, 3.2, 4, 5, 6, 8, 10 })
        {
            int candidate = (int)Math.Round(step * magnitude);
            if (candidate >= value && candidate % lines == 0) return candidate;
        }
        return (int)Math.Round(10 * magnitude);
    }

    public static float SegmentGap(float segment, float gap) => Math.Max(0, Math.Min(gap, segment / 3));
}
