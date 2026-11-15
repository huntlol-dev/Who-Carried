namespace WhoCarried.Core;

public enum WhoFilter { All, Coop, Solo }
public enum HistorySort { Started, Floor, Ascension, TeamDamage }
public enum DateGroupKind { Today, Yesterday, Last7Days, Month }
public readonly record struct DateGroup(DateGroupKind Kind, int Year = 0, int Month = 0);

public sealed record HistoryFilter(WhoFilter Who = WhoFilter.All, RunResult? Result = null, string? MateId = null)
{
    public bool Any => Who != WhoFilter.All || Result != null || MateId != null;

    /// <summary>Solo has no teammates, so it clears the chosen mate.</summary>
    public HistoryFilter WithWho(WhoFilter who) => this with { Who = who, MateId = who == WhoFilter.Solo ? null : MateId };

    public HistoryFilter ToggleResult(RunResult result) => this with { Result = Result == result ? null : result };

    /// <summary>Choosing a mate while Solo switches to All; choosing the same mate again clears it.</summary>
    public HistoryFilter ToggleMate(string id) => MateId == id
        ? this with { MateId = null }
        : this with { MateId = id, Who = Who == WhoFilter.Solo ? WhoFilter.All : Who };

    public bool Matches(RunEntry run)
    {
        if (run.Result == RunResult.Unreadable) return !Any;
        if (Who == WhoFilter.Coop && run.Players.Count <= 1) return false;
        if (Who == WhoFilter.Solo && run.Players.Count != 1) return false;
        if (Result != null && run.Result != Result) return false;
        if (MateId != null && !run.Players.Skip(1).Any(p => p.Id.Length > 0 && p.Id == MateId)) return false;
        return true;
    }
}

/// <summary>Name comes from their most recently played run; "" if never known.</summary>
public sealed record Mate(string Id, string Name, int Runs);

public sealed record RowSlots(IReadOnlyList<RunPlayer> Shown, IReadOnlyList<RunPlayer> Hidden);

public static class HistoryList
{
    public const int TopMates = 3;
    public const int TeammateSlots = 3;

    public static IReadOnlyList<RunEntry> Filter(IReadOnlyList<RunEntry> runs, HistoryFilter filter) =>
        runs.Where(filter.Matches).ToList();

    public static int Count(IReadOnlyList<RunEntry> runs, HistoryFilter filter) => runs.Count(filter.Matches);

    /// <summary>Everyone you've played with, most runs together first, then by name. Counts ignore the current filter.</summary>
    public static IReadOnlyList<Mate> Mates(IReadOnlyList<RunEntry> runs)
    {
        var counts = new Dictionary<string, int>();
        var names = new Dictionary<string, (DateTime When, string Name)>();
        foreach (var run in runs)
        {
            if (run.Result == RunResult.Unreadable) continue;
            foreach (var id in run.Players.Skip(1).Select(p => p.Id).Where(id => id.Length > 0).Distinct())
                counts[id] = counts.GetValueOrDefault(id) + 1;
            foreach (var p in run.Players.Skip(1))
            {
                if (p.Id.Length == 0 || p.Name.Length == 0) continue;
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

    /// <summary>The name a player goes by now, or null when the given name is already it or none is known.</summary>
    public static string? RenamedTo(IReadOnlyList<Mate> mates, RunPlayer player)
    {
        if (player.Id.Length == 0) return null;
        var mate = mates.FirstOrDefault(m => m.Id == player.Id);
        if (mate == null || mate.Name.Length == 0 || mate.Name == player.Name) return null;
        return mate.Name;
    }

    /// <summary>
    /// Teammates for a row: all of them up to three; past three, two shown and the rest hidden. Whoever dealt the most
    /// (<see cref="RunEntry.Top"/>) is never hidden: if they'd be past the shown two, they take the second slot. They
    /// are matched by position, since two players can be equal by value.
    /// </summary>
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

    /// <summary>
    /// Runs with no value for the chosen column (unreadable, floor unknown, ascension not saved) always come last.
    /// </summary>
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

        var withValue = runs.Where(r => Value(r) != null);
        var ordered = (descending ? withValue.OrderByDescending(r => Value(r)) : withValue.OrderBy(r => Value(r)))
            .ThenByDescending(r => r.Started);
        return ordered.Concat(runs.Where(r => Value(r) == null).OrderByDescending(r => r.Started)).ToList();
    }

    /// <summary>Calendar dates, not 24-hour spans. A start after <paramref name="today"/> (a clock set forward) counts as today.</summary>
    public static DateGroup GroupOf(DateTime started, DateTime today)
    {
        int daysAgo = (today.Date - started.Date).Days;
        if (daysAgo <= 0) return new DateGroup(DateGroupKind.Today);
        if (daysAgo == 1) return new DateGroup(DateGroupKind.Yesterday);
        if (daysAgo <= 6) return new DateGroup(DateGroupKind.Last7Days);
        return new DateGroup(DateGroupKind.Month, started.Year, started.Month);
    }

    /// <summary>The selection after the visible rows changed: kept if still visible, otherwise the first visible, otherwise null.</summary>
    public static string? Select(IReadOnlyList<RunEntry> visible, string? selected)
    {
        if (selected != null && visible.Any(r => r.Name == selected)) return selected;
        return visible.Count > 0 ? visible[0].Name : null;
    }
}
