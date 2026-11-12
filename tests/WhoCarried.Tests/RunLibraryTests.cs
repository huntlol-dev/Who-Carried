using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class RunLibraryTests
{
    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "whocarried-tests", Guid.NewGuid().ToString("N"), "runs");

    private static RunStats Stats(string key, bool finished, bool? victory, params (string Id, int Damage)[] players)
    {
        var stats = new RunStats { RunKey = key, Finished = finished, Victory = victory };
        foreach ((string id, int damage) in players) stats.Players[id] = new PlayerTotals { DamageDealt = damage };
        return stats;
    }

    private static RunInfo Info(string local, params (string Id, string Name, string CharId)[] players)
    {
        var info = new RunInfo { LocalPlayer = local, GameBuild = "v9.9.9", WhoCarried = "1.2.3" };
        info.Mods.Add(new RunInfo.ModVersion { Id = "ModA", Version = "1" });
        info.Mods.Add(new RunInfo.ModVersion { Id = "ModB", Version = "2" });
        foreach ((string id, string name, string charId) in players)
            info.Players.Add(new RunInfo.PlayerEntry { Id = id, Name = name, CharacterId = charId, CharacterName = charId == "" ? "" : "Char" + charId, Colour = "ff0000" });
        return info;
    }

    private static RunSummary Summary(int floor, params (string Id, int Damage)[] players)
    {
        var summary = new RunSummary { Finished = true, Victory = true, Floor = floor, Ascension = 6, Seconds = 4899 };
        foreach ((string id, int damage) in players) summary.Players[id] = new RunSummary.PlayerSummary { Damage = damage };
        return summary;
    }

    private static string Folder(string root, string name, RunStats? stats = null, RunInfo? info = null, RunSummary? summary = null)
    {
        string folder = Path.Combine(root, name);
        Directory.CreateDirectory(folder);
        if (stats != null) RunStatsStore.Save(stats, Path.Combine(folder, RunFolders.StatsFile));
        if (info != null) RunInfo.Save(info, Path.Combine(folder, RunFolders.InfoFile));
        if (summary != null) RunSummary.Save(summary, Path.Combine(folder, RunFolders.SummaryFile));
        return folder;
    }

    private static readonly (string, int)[] Four = { ("1", 100), ("2", 400), ("3", 250), ("4", 50) };

    private static RunInfo FourInfo(string local) =>
        Info(local, ("1", "Ann", "A"), ("2", "Bo", "B"), ("3", "Cy", "C"), ("4", "Di", "D"));

    [Test]
    public static void FullRunReadsEverything()
    {
        string root = NewRoot();
        Folder(root, "2026-11-07_2205_SEED", Stats("SEED:1", true, true, Four), FourInfo("1"), Summary(43, Four));
        RunEntry e = RunLibrary.Read(new RunFolders(root)).Single();
        Check.True(e.Result == RunResult.Victory, "result");
        Check.Equal(43, e.Floor, "floor");
        Check.Equal(6, e.Ascension, "ascension");
        Check.Equal(4899L, e.Seconds, "seconds");
        Check.Equal(4, e.Players.Count, "players");
        Check.Equal(400, e.Players[1].Damage, "damage");
        Check.True(e.HasInfo && e.HasSummary, "has parts");
        Check.Equal(800, e.TeamDamage, "team damage");
        Check.Equal("Bo", e.Top!.Name, "top");
        Check.True(!e.Solo, "not solo");
        Check.Equal("SEED", e.Seed, "seed");
        Check.Equal("v9.9.9", e.GameBuild, "build");
        Check.Equal("1.2.3", e.ModVersion, "mod version");
        Check.Equal(2, e.Mods, "mods");
        Check.Equal("ff0000", e.Players[0].ColorHex, "colour");
        Check.Equal("2026-11-07_2205_SEED", e.Name, "name");
        Check.Equal(new DateTime(2026, 11, 7, 22, 5, 0), e.Started, "started");
    }

    [Test]
    public static void LocalPlayerComesFirst()
    {
        string root = NewRoot();
        Folder(root, "2026-11-07_2205_SEED", Stats("SEED:1", true, false, Four), FourInfo("3"), Summary(10, Four));
        RunEntry e = RunLibrary.Read(new RunFolders(root)).Single();
        Check.True(e.Result == RunResult.Defeat, "defeat");
        Check.Equal("3,1,2,4", string.Join(",", e.Players.Select(p => p.Id)), "order");
    }

    [Test]
    public static void NoSummaryUsesStatsAndLastFightFloor()
    {
        string root = NewRoot();
        RunStats stats = Stats("SEED:1", false, null, ("1", 70));
        stats.Fights.Add(new FightBucket { Floor = 3 });
        stats.Fights.Add(new FightBucket { Floor = 9 });
        Folder(root, "2026-11-07_2205_SEED", stats, Info("1", ("1", "Ann", "A")));
        RunEntry e = RunLibrary.Read(new RunFolders(root)).Single();
        Check.True(e.Result == RunResult.Unfinished, "unfinished");
        Check.True(e.Ascension == null, "ascension");
        Check.True(e.Seconds == null, "seconds");
        Check.Equal(9, e.Floor, "floor");
        Check.Equal(70, e.Players[0].Damage, "damage");
        Check.True(!e.HasSummary && e.HasInfo, "parts");
        Check.True(e.Solo, "solo");
    }

    [Test]
    public static void NoInfoBorrowsNamesByIdFromOtherRuns()
    {
        string root = NewRoot();
        string older = Folder(root, "2026-11-01_1000_AAA", Stats("AAA:1", true, true, ("7", 5), ("8", 6)));
        string newer = Folder(root, "2026-11-05_1000_BBB", Stats("BBB:1", true, true, ("7", 1)), Info("7", ("7", "Jo", "X")));
        File.SetLastWriteTimeUtc(Path.Combine(older, RunFolders.StatsFile), new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(Path.Combine(newer, RunFolders.StatsFile), new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(Path.Combine(newer, RunFolders.InfoFile), new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc));
        RunEntry a = RunLibrary.Read(new RunFolders(root)).Single(r => r.Name.EndsWith("AAA"));
        Check.True(!a.HasInfo, "no info");
        Check.Equal("Jo", a.Players.Single(p => p.Id == "7").Name, "borrowed");
        Check.Equal("", a.Players.Single(p => p.Id == "8").Name, "unknown id");
        Check.Equal("", a.Players.Single(p => p.Id == "7").CharacterId, "character not saved");
    }

    [Test]
    public static void UnreadableStatsGivesAnUnreadableEntry()
    {
        string root = NewRoot();
        string folder = Folder(root, "2026-11-07_2205_SEED");
        File.WriteAllText(Path.Combine(folder, RunFolders.StatsFile), "garbage");
        RunEntry e = RunLibrary.Read(new RunFolders(root)).Single();
        Check.True(e.Result == RunResult.Unreadable, "result");
        Check.Equal(0, e.Players.Count, "players");
        Check.Equal(new DateTime(2026, 11, 7, 22, 5, 0), e.Started, "started");
        Check.Equal("SEED", e.Seed, "seed from name");
    }

    [Test]
    public static void FoldersNotNamedLikeRunsAreIgnored()
    {
        string root = NewRoot();
        Folder(root, "2026-11-07_2205_SEED", Stats("SEED:1", true, true, ("1", 1)));
        Directory.CreateDirectory(Path.Combine(root, "backup"));
        File.WriteAllText(Path.Combine(root, "2026-11-08_1000_FILE"), "x");
        Check.Equal(1, RunLibrary.Read(new RunFolders(root)).Count, "listed");
        Check.Equal(1, new RunFolders(root).All().Count, "all");
    }

    [Test]
    public static void ReadingChangesNoLastWriteTime()
    {
        string root = NewRoot();
        string a = Folder(root, "2026-11-07_2205_AAA", Stats("AAA:1", true, true, Four), FourInfo("1"), Summary(5, Four));
        string b = Folder(root, "2026-11-08_2205_BBB", Stats("BBB:1", false, null, ("1", 3)));
        Dictionary<string, DateTime> Snapshot() =>
            new[] { a, b }.SelectMany(Directory.GetFiles).ToDictionary(f => f, File.GetLastWriteTimeUtc);
        var before = Snapshot();
        RunLibrary.Read(new RunFolders(root));
        var after = Snapshot();
        Check.Equal(before.Count, after.Count, "file count");
        foreach (var kv in before) Check.Equal(kv.Value, after[kv.Key], kv.Key);
    }

    [Test]
    public static void SortedNewestStartFirst()
    {
        string root = NewRoot();
        Folder(root, "2026-11-01_1000_AAA", Stats("AAA:1", true, true, ("1", 1)));
        Folder(root, "2026-11-09_1000_CCC", Stats("CCC:1", true, true, ("1", 1)));
        Folder(root, "2026-11-05_1000_BBB", Stats("BBB:1", true, true, ("1", 1)));
        Check.Equal("CCC,BBB,AAA", string.Join(",", RunLibrary.Read(new RunFolders(root)).Select(r => r.Seed)), "order");
    }

    [Test]
    public static void EntryFromLoadedPartsMatchesEntryFromDisk()
    {
        string root = NewRoot();
        RunStats stats = Stats("SEED:1", true, true, Four);
        RunInfo info = FourInfo("3");
        RunSummary summary = Summary(43, Four);
        string folder = Folder(root, "2026-11-07_2205_SEED", stats, info, summary);
        RunEntry disk = RunLibrary.ReadOne(folder);
        RunEntry mem = RunLibrary.Entry(folder, disk.LastPlayed, RunStatsStore.Load(Path.Combine(folder, RunFolders.StatsFile)),
            RunInfo.Load(Path.Combine(folder, RunFolders.InfoFile)), RunSummary.Load(Path.Combine(folder, RunFolders.SummaryFile)));
        Check.Equal(disk.Folder, mem.Folder, "folder");
        Check.Equal(disk.Name, mem.Name, "name");
        Check.Equal(disk.Started, mem.Started, "started");
        Check.Equal(disk.LastPlayed, mem.LastPlayed, "last played");
        Check.True(disk.Result == mem.Result, "result");
        Check.Equal(disk.Players.Count, mem.Players.Count, "players");
        for (int i = 0; i < disk.Players.Count; i++) Check.True(disk.Players[i] == mem.Players[i], "player " + i);
        Check.Equal(disk.Floor, mem.Floor, "floor");
        Check.True(disk.Ascension == mem.Ascension, "ascension");
        Check.True(disk.Seconds == mem.Seconds, "seconds");
        Check.True(disk.HasInfo == mem.HasInfo && disk.HasSummary == mem.HasSummary, "has");
        Check.Equal(disk.Seed, mem.Seed, "seed");
        Check.Equal(disk.GameBuild, mem.GameBuild, "build");
        Check.Equal(disk.ModVersion, mem.ModVersion, "mod version");
        Check.Equal(disk.Mods, mem.Mods, "mods");
    }

    [Test]
    public static void BlankAndMultilineNamesAreCleaned()
    {
        Check.Equal("", RunLibrary.CleanName("  "), "blank");
        Check.Equal("", RunLibrary.CleanName(null), "null");
        Check.Equal("a b", RunLibrary.CleanName("a\nb"), "newline");
        Check.Equal("a b c", RunLibrary.CleanName(" a\tb\r\nc "), "tab and crlf");
        Check.Equal("[b]x[/b]", RunLibrary.CleanName("[b]x[/b]"), "markup kept");
    }

    [Test]
    public static void ImpossibleDateInFolderNameFallsBackToLastPlayed()
    {
        string root = NewRoot();
        string folder = Folder(root, "2026-13-45_9999_X", Stats("X:1", true, true, ("1", 1)));
        RunEntry e = RunLibrary.Read(new RunFolders(root)).Single();
        Check.Equal(e.LastPlayed, e.Started, "started");
        Check.Equal(e.LastPlayed, RunFolders.LastPlayed(folder).ToLocalTime(), "local");
    }

    [Test]
    public static void SameSeedTwiceGivesTwoEntries()
    {
        string root = NewRoot();
        Folder(root, "2026-11-07_2205_SEED", Stats("SEED:1", true, true, ("1", 1)));
        Folder(root, "2026-11-07_2205_SEED-2", Stats("SEED:1", true, true, ("1", 1)));
        var all = RunLibrary.Read(new RunFolders(root));
        Check.Equal(2, all.Count, "entries");
        Check.True(all[0].Name != all[1].Name, "names differ");
    }

    [Test]
    public static void StartOfParsesAFolderName()
    {
        Check.Equal(new DateTime(2026, 11, 7, 22, 5, 0, DateTimeKind.Local), RunFolders.StartOf("2026-11-07_2205_SEED")!.Value, "start");
        Check.True(RunFolders.StartOf("2026-11-07_2205_SEED")!.Value.Kind == DateTimeKind.Local, "local");
    }

    [Test]
    public static void StartOfRefusesAnImpossibleDate()
    {
        Check.True(RunFolders.StartOf("2026-13-45_9999_X") == null, "impossible");
        Check.True(RunFolders.StartOf("2026-02-30_1000_X") == null, "feb 30");
        Check.True(RunFolders.StartOf("backup") == null, "not a run");
    }

    [Test]
    public static void NullsInValidJsonNeverLoseTheList()
    {
        string root = NewRoot();
        Folder(root, "2026-11-01_1000_GOOD", Stats("GOOD:1", true, true, ("1", 5)));
        string a = Folder(root, "2026-11-02_1000_NULLINFO", Stats("N:1", true, true, ("1", 5)));
        File.WriteAllText(Path.Combine(a, RunFolders.InfoFile), "{\"Players\":null}");
        string b = Folder(root, "2026-11-03_1000_NULLSTATS");
        File.WriteAllText(Path.Combine(b, RunFolders.StatsFile), "{\"Players\":null,\"Fights\":null}");
        string c = Folder(root, "2026-11-04_1000_NULLELEMENTS");
        File.WriteAllText(Path.Combine(c, RunFolders.StatsFile), "{\"Players\":{\"1\":null},\"Fights\":[null]}");
        File.WriteAllText(Path.Combine(c, RunFolders.InfoFile), "{\"Players\":[null]}");
        var all = RunLibrary.Read(new RunFolders(root));
        Check.Equal(4, all.Count, "all listed");
        Check.Equal(5, all.Single(r => r.Name.EndsWith("GOOD")).Players[0].Damage, "good run intact");
    }

    [Test]
    public static void ASkippedFolderIsNeitherReadNorListed()
    {
        string root = NewRoot();
        string older = Folder(root, "2026-11-01_1000_AAA", Stats("AAA:1", true, true, ("7", 5), ("8", 6)));
        string named = Folder(root, "2026-11-03_1000_CCC", Stats("CCC:1", true, true, ("8", 1)), Info("8", ("8", "Kit", "X")));
        string live = Folder(root, "2026-11-05_1000_BBB", Stats("BBB:1", false, null, ("7", 1)), Info("7", ("7", "Jo", "X")));
        File.SetLastWriteTimeUtc(Path.Combine(older, RunFolders.StatsFile), new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc));
        foreach (string file in Directory.GetFiles(named))
            File.SetLastWriteTimeUtc(file, new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc));

        var read = RunLibrary.Read(new RunFolders(root), "2026-11-05_1000_BBB");
        Check.Equal("2026-11-03_1000_CCC,2026-11-01_1000_AAA", string.Join(",", read.Select(r => r.Name)), "the skipped run isn't listed");
        RunEntry a = read.Single(r => r.Name.EndsWith("AAA"));
        Check.Equal("", a.Players.Single(p => p.Id == "7").Name, "nothing borrowed from the skipped run's files");
        Check.Equal("Kit", a.Players.Single(p => p.Id == "8").Name, "still borrowed from the other runs");

        // The run being played, added from memory, lends its names like any other.
        RunEntry fromMemory = RunLibrary.Entry(live, DateTime.Now, Stats("BBB:1", false, null, ("7", 1)), Info("7", ("7", "Jo", "X")), null);
        var all = RunLibrary.WithNames(read.Append(fromMemory));
        Check.Equal("2026-11-05_1000_BBB,2026-11-03_1000_CCC,2026-11-01_1000_AAA", string.Join(",", all.Select(r => r.Name)), "newest first");
        Check.Equal("Jo", all.Single(r => r.Name.EndsWith("AAA")).Players.Single(p => p.Id == "7").Name, "borrowed from the live run");
    }

    [Test]
    public static void APlayerWithANullIdNeverLosesTheList()
    {
        string root = NewRoot();
        Folder(root, "2026-11-01_1000_GOOD", Stats("GOOD:1", true, true, ("1", 5)), Info("1", ("1", "Ann", "A")));
        string a = Folder(root, "2026-11-02_1000_NULLID", Stats("N:1", true, true, ("1", 5)));
        File.WriteAllText(Path.Combine(a, RunFolders.InfoFile), "{\"LocalPlayer\":\"1\",\"Players\":[{\"Id\":null,\"Name\":\"Zed\"}]}");
        var all = RunLibrary.Read(new RunFolders(root));
        Check.Equal(2, all.Count, "both listed");
        Check.Equal("Victory", all.Single(r => r.Name.EndsWith("NULLID")).Result.ToString(), "the run with a null id is still readable");
        Check.Equal("Ann", all.Single(r => r.Name.EndsWith("GOOD")).Players[0].Name, "good run intact");
    }
}
