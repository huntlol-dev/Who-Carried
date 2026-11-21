namespace WhoCarried.Core;

public static class OldRunFiles
{
    private static readonly (string Stats, string Log)[] Pairs =
    {
        ("current_run.dat", "events.log"),
        ("current_run.previous.dat", "events.previous.log"),
    };

    public static (int Moved, string? Error) Move(string dataDir, RunFolders runs)
    {
        if (!Pairs.Any(p => File.Exists(Path.Combine(dataDir, p.Stats)) || File.Exists(Path.Combine(dataDir, p.Log))))
            return (0, null);

        int moved = 0;
        string? error = null;
        foreach ((string statsName, string logName) in Pairs)
        {
            string statsPath = Path.Combine(dataDir, statsName), logPath = Path.Combine(dataDir, logName);
            string statsKey = File.Exists(statsPath) ? RunStatsStore.Load(statsPath)?.RunKey ?? "" : "";
            string logKey = File.Exists(logPath) ? LogKey(logPath) : "";
            if (statsKey.Length > 0 && logKey.Length > 0 && RunFolders.Seed(statsKey) == RunFolders.Seed(logKey))
                logKey = statsKey;
            // Both looked at before either moves: the log mustn't take its stats file's move for the partner being gone.
            bool statsInRoot = File.Exists(statsPath), logInRoot = File.Exists(logPath);
            if (statsKey.Length > 0) MoveOne(statsPath, statsKey, RunFolders.StatsFile, RunFolders.LogFile, logInRoot);
            if (logKey.Length > 0) MoveOne(logPath, logKey, RunFolders.LogFile, RunFolders.StatsFile, statsInRoot);
        }
        return (moved, error);

        void MoveOne(string source, string runKey, string fileName, string partnerName, bool partnerInRoot)
        {
            try
            {
                string? folder = partnerInRoot ? null : PartnersFolder(runs, runKey, fileName, partnerName);
                folder ??= Path.Combine(runs.Root, RunFolders.Name(runKey, File.GetLastWriteTime(source)));
                Directory.CreateDirectory(folder);
                File.Move(source, Path.Combine(folder, fileName), overwrite: false);
                moved++;
            }
            catch (Exception e)
            {
                error ??= $"{Path.GetFileName(source)}: {e.Message}";
            }
        }
    }

    private static string? PartnersFolder(RunFolders runs, string runKey, string fileName, string partnerName) =>
        runs.FoldersFor(RunFolders.Seed(runKey))
            .Where(f => File.Exists(Path.Combine(f, partnerName)) && !File.Exists(Path.Combine(f, fileName)))
            .OrderByDescending(RunFolders.SafeLastPlayed)
            .FirstOrDefault();

    private static string LogKey(string path)
    {
        try { return LogReplay.RunKeyOf(File.ReadLines(path)); }
        catch (Exception) { return ""; }
    }
}
