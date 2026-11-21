using System.Globalization;
using System.Text.RegularExpressions;

namespace WhoCarried.Core;

public sealed class RunFolders(string root)
{
    public const string StatsFile = "stats.dat";
    public const string LogFile = "events.log";
    public const string InfoFile = "run.json";
    public const string SummaryFile = "summary.json";

    public const int Keep = 100;

    private const int PrefixLength = 16;
    private static readonly Regex RunName = new(@"^\d{4}-\d{2}-\d{2}_\d{4}_[^\\/]+$", RegexOptions.Compiled);
    private static readonly Regex ClashSuffix = new(@"-\d+$", RegexOptions.Compiled);

    public string Root { get; } = root;

    public static string Seed(string runKey)
    {
        int colon = runKey.LastIndexOf(':');
        return colon < 0 ? runKey : runKey[..colon];
    }

    public static long StartTime(string runKey)
    {
        int colon = runKey.LastIndexOf(':');
        return colon >= 0 && long.TryParse(runKey[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out long t) ? t : 0;
    }

    public static string Name(string runKey, DateTime fallbackLocal)
    {
        long start = StartTime(runKey);
        DateTime when = start > 0 ? DateTimeOffset.FromUnixTimeSeconds(start).LocalDateTime : fallbackLocal;
        return when.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture) + "_" + SafeSeed(Seed(runKey));
    }

    public static bool IsRunFolderName(string name) => RunName.IsMatch(name);

    public static DateTime LastPlayed(string folder)
    {
        DateTime newest = Directory.GetLastWriteTimeUtc(folder);
        bool any = false;
        foreach (string file in Directory.EnumerateFiles(folder))
        {
            DateTime written = File.GetLastWriteTimeUtc(file);
            if (!any || written > newest) newest = written;
            any = true;
        }
        return newest;
    }

    public string Create(string runKey, DateTime now)
    {
        string name = Name(runKey, now);
        string path = Path.Combine(Root, name);
        for (int n = 2; Directory.Exists(path); n++) path = Path.Combine(Root, $"{name}-{n}");
        Directory.CreateDirectory(path);
        return path;
    }

    public IReadOnlyList<string> All() => RunFoldersOrEmpty().ToList();

    public static DateTime? StartOf(string folderName)
    {
        if (!IsRunFolderName(folderName)) return null;
        return DateTime.TryParseExact(folderName[..15], "yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t)
            ? DateTime.SpecifyKind(t, DateTimeKind.Local)
            : null;
    }

    public string? Newest() => RunFoldersOrEmpty().OrderByDescending(SafeLastPlayed).FirstOrDefault();

    public string? Named(string name)
    {
        name = name.Trim();
        if (!IsRunFolderName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        string path = Path.Combine(Root, name);
        return Directory.Exists(path) ? path : null;
    }

    public int Prune(int keep, string? active, Action<string>? onError = null) => Prune(keep, active, onError, TryLastPlayed);

    internal int Prune(int keep, string? active, Action<string>? onError, Func<string, DateTime?> lastPlayed)
    {
        var dated = new List<(string Folder, DateTime Played)>();
        foreach (string folder in RunFoldersOrEmpty())
        {
            if (lastPlayed(folder) is DateTime played) dated.Add((folder, played));
            else onError?.Invoke($"{Path.GetFileName(folder)}: can't tell when it was last played, kept");
        }
        List<string> folders = dated.OrderByDescending(d => d.Played).Select(d => d.Folder).ToList();
        bool IsActive(string folder) =>
            active != null && string.Equals(Path.GetFullPath(folder), Path.GetFullPath(active), StringComparison.OrdinalIgnoreCase);
        int kept = folders.Any(IsActive) ? 1 : 0, deleted = 0;
        foreach (string folder in folders)
        {
            if (IsActive(folder)) continue;
            if (kept < keep)
            {
                kept++;
                continue;
            }
            try
            {
                Directory.Delete(folder, recursive: true);
                deleted++;
            }
            catch (Exception e)
            {
                onError?.Invoke($"{Path.GetFileName(folder)}: {e.Message}");
            }
        }
        return deleted;
    }

    public sealed record Resumable(string Folder, RunStats Stats);

    public Resumable? FindResumable(string runKey, bool loadedFromSave)
    {
        string seed = Seed(runKey);
        var candidates = new List<(string Folder, RunStats Stats, DateTime Played)>();
        foreach (string folder in FoldersFor(seed))
        {
            RunStats? stats = RunStatsStore.Load(Path.Combine(folder, StatsFile));
            if (stats == null || stats.Finished) continue;
            candidates.Add((folder, stats, SafeLastPlayed(folder)));
        }
        var ordered = candidates.OrderByDescending(c => c.Played).ToList();
        var pick = ordered.FirstOrDefault(c => (c.Stats.RunKey ?? "") == runKey);
        if (pick.Folder == null && loadedFromSave) pick = ordered.FirstOrDefault(c => Seed(c.Stats.RunKey ?? "") == seed);
        if (pick.Folder == null) return null;
        pick.Stats.RunKey = runKey;
        return new Resumable(pick.Folder, pick.Stats);
    }

    internal IEnumerable<string> FoldersFor(string seed)
    {
        string safe = SafeSeed(seed);
        return RunFoldersOrEmpty().Where(folder =>
        {
            string rest = Path.GetFileName(folder)[PrefixLength..];
            return rest == safe || ClashSuffix.Replace(rest, "") == safe;
        });
    }

    private IEnumerable<string> RunFoldersOrEmpty()
    {
        try
        {
            return Directory.Exists(Root)
                ? Directory.GetDirectories(Root).Where(d => IsRunFolderName(Path.GetFileName(d))).ToList()
                : new List<string>();
        }
        catch (Exception)
        {
            return new List<string>();
        }
    }

    internal static DateTime SafeLastPlayed(string folder) => TryLastPlayed(folder) ?? DateTime.MinValue;

    private static DateTime? TryLastPlayed(string folder)
    {
        try { return LastPlayed(folder); }
        catch (Exception) { return null; }
    }

    private static string SafeSeed(string seed)
    {
        if (seed.Length == 0) return "NOSEED";
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(seed.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }
}
