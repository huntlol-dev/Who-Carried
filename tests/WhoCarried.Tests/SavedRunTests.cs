using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class SavedRunTests
{
    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "whocarried-tests", Guid.NewGuid().ToString("N"), "runs");

    private static string Folder(string root, string name = "2026-11-07_2205_SEEDX")
    {
        string folder = Path.Combine(root, name);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static RunStats Stats(bool finished, bool? victory)
    {
        var stats = new RunStats { RunKey = "SEEDX:1789137571", Finished = finished, Victory = victory };
        stats.Players["11"] = new PlayerTotals { DamageDealt = 300 };
        stats.Players["22"] = new PlayerTotals { DamageDealt = 120 };
        stats.BeginFight(1, 4, "Slimes", "monster");
        stats.BeginFight(2, 19, "Guards", "elite");
        return stats;
    }

    private static RunInfo Info()
    {
        var info = new RunInfo { LocalPlayer = "11" };
        info.Players.Add(new RunInfo.PlayerEntry { Id = "11", Name = "Ann", CharacterId = "CHARACTER.A", CharacterName = "Alpha", Colour = "ff0000" });
        info.Players.Add(new RunInfo.PlayerEntry { Id = "22", Name = "Bo", CharacterId = "CHARACTER.B", CharacterName = "Beta", Colour = "00ff00" });
        return info;
    }

    private static DeckCard Card(string id, int up = 0) => new(id, id + " label", "Attack", "Common", up);

    private static readonly IReadOnlyDictionary<ulong, DefenseTotals> Defense = new Dictionary<ulong, DefenseTotals>
    {
        [11UL] = new DefenseTotals(50, 10, 20, 80, 100),
        [22UL] = new DefenseTotals(70, 5, 30, 90, 200),
    };

    private static readonly IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> Decks = new Dictionary<ulong, IReadOnlyList<DeckCard>>
    {
        [11UL] = new List<DeckCard> { Card("ONE"), Card("ONE"), Card("TWO", 1) },
        [22UL] = new List<DeckCard> { Card("THREE") },
    };

    private static List<PlayerInfo> People() => new()
    {
        new PlayerInfo(11, "Ann", "Alpha", "ff0000", "CHARACTER.A"),
        new PlayerInfo(22, "Bo", "Beta", "00ff00", "CHARACTER.B"),
    };

    [Test]
    public static void BossIdentitySurvivesLogsAndSavedSummaries()
    {
        var log = LogReplay.Parse(new[] { "[F1 A1] fight start: 仪式兽 {ENCOUNTER.CEREMONIAL_BEAST_BOSS} [boss]" });
        var fight = log.Stats.Fights.Single();
        Check.Equal("仪式兽", fight.Label, "the encounter id is not part of the translated title");
        Check.Equal("boss", fight.Room, "room");
        Check.Equal("CEREMONIAL_BEAST_BOSS", fight.EncounterId, "replayed id");
        var stats = Stats(true, true);
        stats.Fights.Clear();
        stats.Fights.Add(fight);
        string folder = Folder(NewRoot());
        string path = Path.Combine(folder, RunFolders.StatsFile);
        RunStatsStore.Save(stats, path);
        RunSummary.Save(RunSummary.From(stats, new RunFacts(1, 0, 42, "SEEDX", 1), Defense, Decks),
            Path.Combine(folder, RunFolders.SummaryFile));
        var saved = SavedRun.Load(folder, history: _ => throw new Exception("unexpected disk lookup"));
        Check.Equal(fight.EncounterId, saved!.View.FightPoints.Single().HistoryIcon, "new save");
        fight.EncounterId = "";
        RunStatsStore.Save(stats, path);
        var restored = SavedRun.Load(folder, history: _ => RunHistory.Parse("""
            {"map_point_history":[[{"map_point_type":"boss","rooms":[{"model_id":"ENCOUNTER.CEREMONIAL_BEAST_BOSS"}]}]]}
            """));
        Check.Equal("CEREMONIAL_BEAST_BOSS", restored!.View.FightPoints.Single().HistoryIcon, "old save with summary");
        Check.Equal("", RunStatsStore.Load(path)!.Fights.Single().EncounterId, "the old file stays unchanged");
    }

    [Test]
    public static void HiddenFightsRespectEncounterTypeAndAmbiguousFloors()
    {
        var history = RunHistory.Parse("""
            {"map_point_history":[[
              {"map_point_type":"unknown","rooms":[{"model_id":"EVENT.TEST"},{"model_id":"ENCOUNTER.BYRDONIS_ELITE"}]},
              {"map_point_type":"boss","rooms":[{"model_id":"ENCOUNTER.X"},{"model_id":"ENCOUNTER.Y"}]}
            ]]}
            """);
        var stats = new RunStats();
        stats.BeginFight(1, 1, "hidden");
        stats.BeginFight(1, 2, "ambiguous");
        history.RestoreRooms(stats);
        var fight = stats.Fights[0];
        Check.Equal("unknown_elite", new FightPoint(1, 1, "", fight.Room, fight.EncounterId).HistoryIcon, "hidden elite");
        Check.Equal("unknown_monster", new FightPoint(1, 1, "", "unknown").HistoryIcon, "hidden monster");
        Check.Equal("", stats.Fights[1].EncounterId, "do not assume which fight was recorded");
    }

    [Test]
    public static void AFullFolderGivesTheSameViewAsTheLiveBuild()
    {
        RunStats stats = Stats(true, true);
        var facts = new RunFacts(43, 6, 4899, "SEEDX", 3);
        RecapView expected = RecapBuilder.Build(stats, People(), Defense, RecapBuilder.HeaderText(true, 3, 43), true, Decks, null, facts);

        string folder = Folder(NewRoot());
        RunStatsStore.Save(stats, Path.Combine(folder, RunFolders.StatsFile));
        RunInfo.Save(Info(), Path.Combine(folder, RunFolders.InfoFile));
        RunSummary.Save(RunSummary.From(stats, facts, Defense, Decks), Path.Combine(folder, RunFolders.SummaryFile));

        SavedRun run = SavedRun.Load(folder)!;
        Check.True(!run.DetailsMissing, "details present");
        RecapView v = run.View;
        Check.Equal(expected.Header, v.Header, "header");
        Check.True(v.Victory == true, "victory");
        Check.Equal(expected.Overview.Count, v.Overview.Count, "overview rows");
        for (int i = 0; i < expected.Overview.Count; i++)
        {
            Check.Equal(expected.Overview[i].Label, v.Overview[i].Label, "overview label " + i);
            Check.Equal(expected.Overview[i].Value, v.Overview[i].Value, "overview value " + i);
        }
        Check.Equal(expected.Decks.Count, v.Decks.Count, "decks");
        for (int i = 0; i < expected.Decks.Count; i++)
        {
            Check.Equal(expected.Decks[i].CardCount, v.Decks[i].CardCount, "card count " + i);
            Check.Equal(string.Join(",", expected.Decks[i].Entries.Select(e => $"{e.Id}/{e.UpgradedCount}/{e.Count}")),
                string.Join(",", v.Decks[i].Entries.Select(e => $"{e.Id}/{e.UpgradedCount}/{e.Count}")), "entries " + i);
        }
        Check.Equal(expected.Defense.Count, v.Defense.Count, "defense rows");
        for (int i = 0; i < expected.Defense.Count; i++)
            Check.True(expected.Defense[i] == v.Defense[i], "defense row " + i);
    }

    [Test]
    public static void NoSummaryAndNoGameRunLeavesDecksEmptyAndSaysSo()
    {
        string folder = Folder(NewRoot());
        RunStatsStore.Save(Stats(true, false), Path.Combine(folder, RunFolders.StatsFile));
        RunInfo.Save(Info(), Path.Combine(folder, RunFolders.InfoFile));
        SavedRun run = SavedRun.Load(folder)!;
        Check.True(run.DetailsMissing, "details missing");
        Check.True(run.View.Decks.All(d => d.CardCount == 0), "no cards");
        Check.Equal(RecapBuilder.HeaderText(false, 0, 19), run.View.Header, "floor from the last fight");
        Check.True(run.View.Facts!.Floor == 19, "facts floor");
    }

    [Test]
    public static void NoSummaryUsesTheGameRun()
    {
        string folder = Folder(NewRoot());
        RunStatsStore.Save(Stats(true, false), Path.Combine(folder, RunFolders.StatsFile));
        RunInfo.Save(Info(), Path.Combine(folder, RunFolders.InfoFile));
        var game = new RunHistory(true, 50, 1789137571, new List<RunHistory.PlayerRecord>
        {
            new(11, "CHARACTER.A", new List<(string, int)> { ("CARD.ONE", 0), ("CARD.ONE", 0) }, 123, 45),
            new(22, "CHARACTER.B", new List<(string, int)> { ("CARD.THREE", 1) }, 7, 8),
        }, null, 5320, 4, "GAMESEED");
        SavedRun run = SavedRun.Load(folder, game)!;
        Check.True(!run.DetailsMissing, "details present");
        Check.True(run.View.Victory == false, "stats.dat wins over the game run");
        Check.Equal(2, run.View.Decks.First(d => d.CardCount == 2).CardCount, "deck of two");
        Check.True(run.View.Defense.Any(d => d.Taken == 123 && d.Healed == 45), "taken and healed");
        Check.Equal(50, run.View.Facts!.Floor, "floors");
        Check.Equal(4, run.View.Facts!.Ascension, "ascension");
    }

    [Test]
    public static void AFightWithANullRoomStillOpens()
    {
        string folder = Folder(NewRoot());
        RunStats stats = Stats(true, false);
        stats.Fights[0].Room = null!;
        stats.Fights[1].Room = null!;
        RunStatsStore.Save(stats, Path.Combine(folder, RunFolders.StatsFile));
        Check.True(File.ReadAllText(Path.Combine(folder, RunFolders.StatsFile)).Replace(" ", "").Contains("\"Room\":null"), "a JSON null on disk");
        var game = new RunHistory(true, 50, 1789137571, new List<RunHistory.PlayerRecord>(),
            new Dictionary<int, string> { [4] = "monster" }, 5320, 4, "GAMESEED");
        SavedRun? run = SavedRun.Load(folder, game);
        Check.True(run != null, "opens");
        Check.Equal("monster", run!.View.FightPoints[0].Room, "room filled from the game run");
    }

    [Test]
    public static void NoSummaryTakesAMissingResultFromTheGameRun()
    {
        string folder = Folder(NewRoot());
        RunStatsStore.Save(Stats(false, null), Path.Combine(folder, RunFolders.StatsFile));
        var game = new RunHistory(true, 50, 1789137571, new List<RunHistory.PlayerRecord>(), null, 5320, 4, "GAMESEED");
        SavedRun run = SavedRun.Load(folder, game)!;
        Check.True(run.View.Victory == true, "game run fills the result");
    }

    [Test]
    public static void NoRunJsonNamesPlayersUnknown()
    {
        string folder = Folder(NewRoot());
        RunStatsStore.Save(Stats(true, true), Path.Combine(folder, RunFolders.StatsFile));
        SavedRun run = SavedRun.Load(folder)!;
        Check.Equal(2, run.View.Overview.Count(r => r.Label == HistoryText.Name("")), "two unknown players");
        string solo = Folder(NewRoot());
        var one = new RunStats { RunKey = "SEEDX:1" };
        one.Players["11"] = new PlayerTotals { DamageDealt = 5 };
        RunStatsStore.Save(one, Path.Combine(solo, RunFolders.StatsFile));
        Check.Equal(RecapBuilder.GreyHex, SavedRun.Load(solo)!.View.Overview.Single(r => r.Label == HistoryText.Name("")).ColorHex, "grey");
    }

    [Test]
    public static void UnreadableStatsLoadsNull()
    {
        string root = NewRoot();
        Check.True(SavedRun.Load(Folder(root, "a")) == null, "missing");
        string bad = Folder(root, "b");
        File.WriteAllText(Path.Combine(bad, RunFolders.StatsFile), "not a stats file");
        Check.True(SavedRun.Load(bad) == null, "unreadable");
    }

    [Test]
    public static void AnUnfinishedRunHasNoVictoryAndTheProgressHeader()
    {
        string folder = Folder(NewRoot());
        RunStatsStore.Save(Stats(false, null), Path.Combine(folder, RunFolders.StatsFile));
        var facts = new RunFacts(17, 0, 100, "SEEDX", 2);
        RunSummary.Save(RunSummary.From(Stats(false, null), facts, Defense, Decks), Path.Combine(folder, RunFolders.SummaryFile));
        SavedRun run = SavedRun.Load(folder)!;
        Check.True(run.View.Victory == null, "no victory");
        Check.Equal(RecapBuilder.HeaderText(null, 2, 17), run.View.Header, "progress header");
    }

    [Test]
    public static void StartedComesFromTheFolderName()
    {
        string folder = Folder(NewRoot());
        RunStatsStore.Save(Stats(true, true), Path.Combine(folder, RunFolders.StatsFile));
        Check.Equal(new DateTime(2026, 11, 7, 22, 5, 0), SavedRun.Load(folder)!.Started, "started");
    }

    [Test]
    public static void HeaderTextMatchesTheThreeCases()
    {
        Check.Equal("Victory on floor 49", RecapBuilder.HeaderText(true, 3, 49), "victory");
        Check.Equal("Defeat on floor 37", RecapBuilder.HeaderText(false, 3, 37), "defeat");
        Check.Equal("Act 2, floor 17", RecapBuilder.HeaderText(null, 2, 17), "progress");
    }
}
