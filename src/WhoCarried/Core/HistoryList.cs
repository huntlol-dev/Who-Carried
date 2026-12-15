namespace WhoCarried.Core;

public enum WhoFilter { All, Coop, Solo }
public enum HistorySort { Started, Floor, Ascension, TeamDamage }
public enum DateGroupKind { Today, Yesterday, Last7Days, Month }
public readonly record struct DateGroup(DateGroupKind Kind, int Year = 0, int Month = 0);

public sealed record HistoryFilter(WhoFilter Who = WhoFilter.All, RunResult? Result = null, string? MateId = null)
{
    public bool Any => Who != WhoFilter.All || Result != null || MateId != null;

    public HistoryFilter WithWho(WhoFilter who) => this with { Who = who, MateId = who == WhoFilter.Solo ? null : MateId };

    public HistoryFilter ToggleResult(RunResult result) => this with { Result = Result == result ? null : result };

    public HistoryFilter ToggleMate(string id) => MateId == id
        ? this with { MateId = null }
        : this with { MateId = id, Who = Who == WhoFilter.Solo ? WhoFilter.All : Who };

    public bool Matches(RunEntry run)
    {
        if (run.Result == RunResult.Unreadable) return !Any;
        if (Who == WhoFilter.Coop && run.Players.Count <= 1) return false;
        if (Who == WhoFilter.Solo && run.Players.Count != 1) return false;
        if (Result != null && run.Result != Result) return false;
        if (MateId == null) return true;
        for (int i = 1; i < run.Players.Count; i++)
            if (run.Players[i].Id.Length > 0 && run.Players[i].Id == MateId) return true;
        return false;
    }
}

public sealed record Mate(string Id, string Name, int Runs);

public sealed record RowSlots(IReadOnlyList<RunPlayer> Shown, IReadOnlyList<RunPlayer> Hidden);

public static class HistoryList
{
    public const int TopMates = 3;
    public const int TeammateSlots = 3;

    public static IReadOnlyList<RunEntry> Filter(IReadOnlyList<RunEntry> runs, HistoryFilter filter) =>
        runs.Where(filter.Matches).ToList();

    public static int Count(IReadOnlyList<RunEntry> runs, HistoryFilter filter) => runs.Count(filter.Matches);

    public static IReadOnlyList<Mate> Mates(IReadOnlyList<RunEntry> runs)
    {
        var counts = new Dictionary<string, int>();
        var names = new Dictionary<string, (DateTime When, string Name)>();
        var seen = new HashSet<string>();
        foreach (var run in runs)
        {
            if (run.Result == RunResult.Unreadable) continue;
            seen.Clear();
            for (int i = 1; i < run.Players.Count; i++)
            {
                var p = run.Players[i];
                if (p.Id.Length == 0) continue;
                if (seen.Add(p.Id)) counts[p.Id] = counts.GetValueOrDefault(p.Id) + 1;
                if (p.Name.Length == 0) continue;
                if (!names.TryGetValue(p.Id, out var known) || run.LastPlayed > known.When)
                    names[p.Id] = (run.LastPlayed, p.Name);
            }
        }
        return counts
            .Select(kv => new Mate(kv.Key, names.TryGetValue(kv.Key, out var n) ? n.Name : "", kv.Value))
            .OrderByDescending(m => m.Runs)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToList();
    }

    public static string? RenamedTo(IReadOnlyList<Mate> mates, RunPlayer player)
    {
        if (player.Id.Length == 0) return null;
        var mate = mates.FirstOrDefault(m => m.Id == player.Id);
        if (mate == null || mate.Name.Length == 0 || mate.Name == player.Name) return null;
        return mate.Name;
    }

    public static RowSlots Slots(RunEntry run)
    {
        var mates = run.Players.Skip(1).ToList();
        if (mates.Count <= TeammateSlots) return new RowSlots(mates, Array.Empty<RunPlayer>());
        var shown = Enumerable.Range(0, TeammateSlots - 1).ToList();
        int top = run.Top is RunPlayer best ? mates.FindIndex(m => ReferenceEquals(m, best)) : -1;
        if (top >= shown.Count) shown[^1] = top;
        return new RowSlots(
            shown.Select(i => mates[i]).ToList(),
            Enumerable.Range(0, mates.Count).Where(i => !shown.Contains(i)).Select(i => mates[i]).ToList());
    }

    public static IReadOnlyList<RunEntry> Sort(IReadOnlyList<RunEntry> runs, HistorySort by, bool descending)
    {
        if (by == HistorySort.Started)
            return (descending ? runs.OrderByDescending(r => r.Started) : runs.OrderBy(r => r.Started)).ToList();

        double? Value(RunEntry r)
        {
            if (r.Result == RunResult.Unreadable) return null;
            return by switch
            {
                HistorySort.Floor => r.Floor > 0 ? r.Floor : null,
                HistorySort.Ascension => r.Ascension,
                HistorySort.TeamDamage => r.TeamDamage,
                _ => null,
            };
        }

        double Key(RunEntry run) => Value(run) ?? (descending ? double.NegativeInfinity : double.PositiveInfinity);
        return (descending ? runs.OrderByDescending(Key) : runs.OrderBy(Key))
            .ThenByDescending(r => r.Started).ToList();
    }

    public static DateGroup GroupOf(DateTime started, DateTime today)
    {
        int daysAgo = (today.Date - started.Date).Days;
        if (daysAgo <= 0) return new DateGroup(DateGroupKind.Today);
        if (daysAgo == 1) return new DateGroup(DateGroupKind.Yesterday);
        if (daysAgo <= 6) return new DateGroup(DateGroupKind.Last7Days);
        return new DateGroup(DateGroupKind.Month, started.Year, started.Month);
    }

    public static string? Select(IReadOnlyList<RunEntry> visible, string? selected)
    {
        if (selected != null && visible.Any(r => r.Name == selected)) return selected;
        return visible.Count > 0 ? visible[0].Name : null;
    }
}
