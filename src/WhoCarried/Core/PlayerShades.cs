using static WhoCarried.Core.ColourMath;

namespace WhoCarried.Core;

public static class PlayerShades
{
    public const double Ceiling = 0.78;

    public const double MinRange = 0.12;

    public const double HueCap = 12, HueStep = 3;

    public const double LightStep = 0.01;

    public const double Apart = 20;

    public const double LightCost = 100, HueCost = 0.5;

    public static IReadOnlyList<PlayerInfo> Assign(IReadOnlyList<PlayerInfo> players)
    {
        var result = players.ToArray();
        List<IGrouping<string, int>> groups = Enumerable.Range(0, players.Count)
            .GroupBy(i => Normalize(players[i].ColorHex))
            .ToList();
        if (groups.All(g => g.Count() == 1)) return result;

        var settled = new List<Rgb>();
        foreach (IGrouping<string, int> g in groups)
            if (Parse(players[g.First()].ColorHex) is Rgb c) settled.Add(Readable(c));

        var hues = groups.Select(g => Parse(g.Key) is Rgb c ? ToHsl(Readable(c)).H : (double?)null).ToList();
        for (int gi = 0; gi < groups.Count; gi++)
        {
            if (Parse(groups[gi].Key) is not Rgb raw) continue;
            Rgb baseColour = Readable(raw);
            double direction = AwayFrom(ToHsl(baseColour).H, hues.Where((h, i) => i != gi && h != null).Select(h => h!.Value));
            foreach (int i in groups[gi].Skip(1))
            {
                Rgb shade = Pick(baseColour, direction, settled);
                settled.Add(shade);
                result[i] = players[i] with { ColorHex = Hex(shade) };
            }
        }
        return result;
    }

    private static double AwayFrom(double hue, IEnumerable<double> others)
    {
        double? nearest = null;
        foreach (double other in others)
        {
            double gap = HueGap(hue, other);
            if (nearest == null || Math.Abs(gap) < Math.Abs(nearest.Value)) nearest = gap;
        }
        return nearest > 0 ? -1 : 1;
    }

    private static Rgb Pick(Rgb baseColour, double direction, IReadOnlyList<Rgb> settled)
    {
        (double h, double s, double l) = ToHsl(baseColour);
        double floor = Floor(h, s), top = Math.Max(Ceiling, floor + MinRange);
        Rgb? best = null;
        double bestCost = double.MaxValue, bestNearest = -1;
        bool clear = false;
        for (int li = 0; floor + li * LightStep <= top + 1e-9; li++)
        for (int hi = 0; hi * HueStep <= HueCap + 1e-9; hi++)
        {
            double light = floor + li * LightStep, turn = direction * hi * HueStep;
            Rgb candidate = Round(FromHsl(h + turn, s, light));
            if (Luminance(candidate) < ReadableLuminance) continue;
            double nearest = settled.Count == 0 ? double.MaxValue : settled.Min(c => DeltaE(candidate, c));
            double cost = Math.Abs(light - l) * LightCost + Math.Abs(turn) * HueCost;
            if (nearest >= Apart)
            {
                if (!clear || cost < bestCost) (best, bestCost, clear) = (candidate, cost, true);
            }
            else if (!clear && nearest > bestNearest)
            {
                (best, bestNearest) = (candidate, nearest);
            }
        }
        return best ?? Round(baseColour);
    }

    private static double Floor(double h, double s)
    {
        double lo = 0, hi = 1;
        for (int i = 0; i < 40; i++)
        {
            double mid = (lo + hi) / 2;
            if (Luminance(FromHsl(h, s, mid)) < ReadableLuminance) lo = mid;
            else hi = mid;
        }
        return hi;
    }
}
