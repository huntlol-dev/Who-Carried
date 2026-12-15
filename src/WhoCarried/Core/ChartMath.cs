namespace WhoCarried.Core;

public static class ChartMath
{
    public static int NearestFight(float x, float left, float span, int count)
    {
        if (count < 1) return -1;
        if (count == 1 || span <= 0) return 0;
        int index = Math.Clamp((int)((x - left) / span * (count - 1)), 0, count - 2);
        float a = left + index * span / (count - 1);
        float b = left + (index + 1) * span / (count - 1);
        return Math.Abs(x - a) <= Math.Abs(x - b) ? index : index + 1;
    }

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
