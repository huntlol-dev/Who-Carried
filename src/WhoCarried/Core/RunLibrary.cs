using System.Text.RegularExpressions;

namespace WhoCarried.Core;

public enum RunResult { Victory, Defeat, Unfinished, Unreadable }

/// <summary>Name is "" when not known. CharacterId is "" when not saved.</summary>
public sealed record RunPlayer(string Id, string Name, string CharacterId, string CharacterName, string ColorHex, int Damage);

public sealed record RunEntry(
    string Folder,
    string Name,
    DateTime Started,
    DateTime LastPlayed,
    RunResult Result,
    IReadOnlyList<RunPlayer> Players,
    int Floor,
    int? Ascension,
    long? Seconds,
    bool HasInfo,
    bool HasSummary,
    string Seed, string GameBuild, string ModVersion, int Mods)
{
    public int TeamDamage => Players.Sum(p => p.Damage);
    public RunPlayer? Top => Players.Count > 1 && TeamDamage > 0 ? Players.MaxBy(p => p.Damage) : null;
    public bool Solo => Players.Count == 1;
}

/// <summary>Reads the kept run folders into entries for the history page. Reading never writes, and never throws.</summary>
public static class RunLibrary
{
    private const int PrefixLength = 16;

    /// <summary>Every run, newest start first. Names missing from one run are borrowed from the most recent other run with that id.</summary>
    /// <param name="skip">A folder name not to read or list (the run being played: its files are being written, and
    /// <see cref="WithNames"/> adds it from memory).</param>
    public static IReadOnlyList<RunEntry> Read(RunFolders runs, string? skip = null)
    {
        var entries = new List<RunEntry>();
        foreach (string folder in runs.All())
            if (skip == null || !string.Equals(Path.GetFileName(folder.TrimEnd('\\', '/')), skip, StringComparison.OrdinalIgnoreCase))
                entries.Add(ReadOne(folder));
        return WithNames(entries);
    }

    /// <summary>The entries newest start first, each name missing from one run borrowed from the most recent other run with that id.</summary>
    public static IReadOnlyList<RunEntry> WithNames(IEnumerable<RunEntry> runs)
    {
        List<RunEntry> entries = runs.ToList();
        var names = new Dictionary<string, string>();
        foreach (RunEntry e in entries.OrderBy(e => e.LastPlayed))
            foreach (RunPlayer p in e.Players)
                if (p.Name.Length > 0 && p.Id.Length > 0) names[p.Id] = p.Name;

        var filled = new List<RunEntry>();
        foreach (RunEntry e in entries)
        {
            if (!e.Players.Any(p => p.Name.Length == 0 && names.ContainsKey(p.Id))) { filled.Add(e); continue; }
            filled.Add(e with
            {
                Players = e.Players.Select(p => p.Name.Length == 0 && names.TryGetValue(p.Id, out string? n) ? p with { Name = n } : p).ToList(),
            });
        }
        return filled.OrderByDescending(e => e.Started).ThenByDescending(e => e.Name, StringComparer.Ordinal).ToList();
    }

    public static RunEntry ReadOne(string folder)
    {
        DateTime lastPlayed = DateTime.MinValue;
        RunStats? stats = null;
        RunInfo? info = null;
        RunSummary? summary = null;
        try { lastPlayed = RunFolders.LastPlayed(folder).ToLocalTime(); } catch (Exception) { }
        try { stats = RunStatsStore.Load(Path.Combine(folder, RunFolders.StatsFile)); } catch (Exception) { }
        try { info = RunInfo.Load(Path.Combine(folder, RunFolders.InfoFile)); } catch (Exception) { }
        try { summary = RunSummary.Load(Path.Combine(folder, RunFolders.SummaryFile)); } catch (Exception) { }
        try { return Entry(folder, lastPlayed, stats, info, summary); }
        catch (Exception) { return Entry(folder, lastPlayed, null, null, null); }
    }

    /// <summary>The same entry from parts already in memory (the run being played). <paramref name="lastPlayed"/> is local time.</summary>
    public static RunEntry Entry(string folder, DateTime lastPlayed, RunStats? stats, RunInfo? info, RunSummary? summary)
    {
        string name = Path.GetFileName(folder.TrimEnd('\\', '/'));
        DateTime started = RunFolders.StartOf(name) ?? lastPlayed;
        string nameSeed = name.Length > PrefixLength ? name[PrefixLength..] : "";
        string gameBuild = info?.GameBuild ?? "", modVersion = info?.WhoCarried ?? "";
        int mods = info?.Mods?.Count ?? 0;

        if (stats == null)
            return new RunEntry(folder, name, started, lastPlayed, RunResult.Unreadable, new List<RunPlayer>(), 0, null, null,
                info != null, summary != null, nameSeed, gameBuild, modVersion, mods);

        RunResult result = stats.Finished ? (stats.Victory == true ? RunResult.Victory : RunResult.Defeat) : RunResult.Unfinished;

        int Damage(string id) =>
            summary?.Players != null && summary.Players.TryGetValue(id, out RunSummary.PlayerSummary? s) && s != null ? s.Damage
            : stats.Players?.TryGetValue(id, out PlayerTotals? t) == true && t != null ? t.DamageDealt : 0;

        var players = new List<RunPlayer>();
        if (info != null)
        {
            foreach (RunInfo.PlayerEntry p in info.Players ?? new())
                if (p != null) players.Add(new RunPlayer(p.Id ?? "", CleanName(p.Name), p.CharacterId ?? "", CleanName(p.CharacterName), p.Colour ?? "", Damage(p.Id ?? "")));
            int local = players.FindIndex(p => p.Id == info.LocalPlayer);
            if (local > 0)
            {
                RunPlayer you = players[local];
                players.RemoveAt(local);
                players.Insert(0, you);
            }
        }
        else
        {
            foreach (string id in stats.Players?.Keys ?? Enumerable.Empty<string>())
                players.Add(new RunPlayer(id, "", "", "", "", Damage(id)));
        }

        int floor = summary != null ? summary.Floor : stats.Fights?.Count > 0 ? stats.Fights[^1]?.Floor ?? 0 : 0;
        string runKeySeed = RunFolders.Seed(stats.RunKey ?? "");
        return new RunEntry(folder, name, started, lastPlayed, result, players, floor,
            summary != null ? summary.Ascension : null, summary != null ? summary.Seconds : null,
            info != null, summary != null, runKeySeed.Length > 0 ? runKeySeed : nameSeed, gameBuild, modVersion, mods);
    }

    /// <summary>Trims; newlines and tabs become spaces; "" for blank. Markup is left as typed.</summary>
    public static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        return Regex.Replace(name.Trim(), @"[\r\n\t]+", " ");
    }
}
