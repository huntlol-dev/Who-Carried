using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class HistoryListTests
{
    private static RunPlayer P(string id, string name, int damage = 10) => new(id, name, "CHARACTER.X", "X", "ffffff", damage);

    private static RunEntry Run(string folder, int daysAgo, RunResult result, params RunPlayer[] players) =>
        new(folder, folder, new DateTime(2026, 6, 30).AddDays(-daysAgo), new DateTime(2026, 6, 30).AddDays(-daysAgo), result,
            players, 10, null, 100, true, true, "", "", "", 0);

    private static readonly RunPlayer Me = P("1", "Me");
    private static RunPlayer Jo => P("100", "Jo");
    private static RunPlayer Sam => P("200", "Sam");
    private static RunPlayer OldSam => P("200", "Sammich");
    private static RunPlayer Ash => P("300", "Ash");
    private static RunPlayer Pim => P("400", "Pim");

    // Newest first. Solo: r03 r05. Unreadable: r08.
    private static IReadOnlyList<RunEntry> Runs() => new[]
    {
        Run("r01", 1, RunResult.Victory, Me, Jo, Sam),
        Run("r02", 2, RunResult.Defeat, Me, Jo, Ash),
        Run("r03", 3, RunResult.Victory, Me),
        Run("r04", 4, RunResult.Victory, Me, Jo, Sam),
        Run("r05", 5, RunResult.Defeat, Me),
        Run("r06", 6, RunResult.Unfinished, Me, Jo),
        Run("r07", 7, RunResult.Victory, Me, Pim),
        Run("r08", 8, RunResult.Unreadable),
        Run("r09", 9, RunResult.Defeat, Me, OldSam, Ash),
        Run("r10", 10, RunResult.Victory, Me, Jo, OldSam),
    };

    private static string Names(IReadOnlyList<RunEntry> runs) => string.Join(",", runs.Select(r => r.Folder));

    [Test]
    public static void AllCountsEveryRunIncludingUnreadable() =>
        Check.Equal(10, HistoryList.Count(Runs(), new HistoryFilter()), "all");

    [Test]
    public static void CoopAndSoloSplitTheReadableRuns()
    {
        var runs = Runs();
        Check.Equal(7, HistoryList.Count(runs, new HistoryFilter(WhoFilter.Coop)), "coop");
        Check.Equal(2, HistoryList.Count(runs, new HistoryFilter(WhoFilter.Solo)), "solo");
    }

    [Test]
    public static void ResultFilterMatchesOnlyThatResult()
    {
        var runs = Runs();
        Check.Equal(5, HistoryList.Count(runs, new HistoryFilter(Result: RunResult.Victory)), "victory");
        Check.Equal(3, HistoryList.Count(runs, new HistoryFilter(Result: RunResult.Defeat)), "defeat");
        Check.Equal("r06", Names(HistoryList.Filter(runs, new HistoryFilter(Result: RunResult.Unfinished))), "unfinished only");
    }

    [Test]
    public static void FiltersCombine()
    {
        var f = new HistoryFilter(WhoFilter.Coop, RunResult.Victory, "100");
        Check.Equal("r01,r04,r10", Names(HistoryList.Filter(Runs(), f)), "coop victories with Jo");
    }

    [Test]
    public static void ToggleResultTwiceClearsIt()
    {
        var f = new HistoryFilter().ToggleResult(RunResult.Defeat);
        Check.Equal(RunResult.Defeat, f.Result, "set");
        Check.True(f.ToggleResult(RunResult.Defeat).Result == null, "cleared");
        Check.Equal(RunResult.Victory, f.ToggleResult(RunResult.Victory).Result, "switched");
    }

    [Test]
    public static void SoloClearsTheMate()
    {
        var f = new HistoryFilter(WhoFilter.Coop, null, "100").WithWho(WhoFilter.Solo);
        Check.True(f.MateId == null, "mate cleared");
        Check.Equal(WhoFilter.Solo, f.Who, "solo");
        Check.Equal("100", new HistoryFilter(WhoFilter.Coop, null, "100").WithWho(WhoFilter.All).MateId, "all keeps the mate");
    }

    [Test]
    public static void PickingAMateWhileSoloSwitchesToAll()
    {
        var f = new HistoryFilter(WhoFilter.Solo).ToggleMate("100");
        Check.Equal(WhoFilter.All, f.Who, "who");
        Check.Equal("100", f.MateId, "mate");
        Check.True(f.ToggleMate("100").MateId == null, "same mate again clears");
    }

    [Test]
    public static void MatesAreOrderedByRunsTogether()
    {
        var mates = HistoryList.Mates(Runs());
        Check.Equal("Jo:5,Sam:4,Ash:2,Pim:1", string.Join(",", mates.Select(m => $"{m.Name}:{m.Runs}")), "order");
    }

    [Test]
    public static void ARenamedPlayerIsOneMateUnderTheirLatestName()
    {
        var mates = HistoryList.Mates(Runs());
        Check.Equal(1, mates.Count(m => m.Id == "200"), "one Sam");
        Check.True(mates.All(m => m.Name != "Sammich"), "no Sammich");
    }

    [Test]
    public static void RenamedToGivesTheNewNameOnlyForOldRows()
    {
        var mates = HistoryList.Mates(Runs());
        Check.Equal("Sam", HistoryList.RenamedTo(mates, OldSam), "old name");
        Check.True(HistoryList.RenamedTo(mates, Sam) == null, "current name");
        Check.True(HistoryList.RenamedTo(mates, P("999", "Stranger")) == null, "unknown player");
    }

    [Test]
    public static void TwoPlayersWithTheSameNameAreTwoMates()
    {
        var runs = new[]
        {
            Run("a", 1, RunResult.Victory, Me, P("500", "Kit")),
            Run("b", 2, RunResult.Victory, Me, P("600", "Kit")),
        };
        Check.Equal(2, HistoryList.Mates(runs).Count, "two mates");
    }

    [Test]
    public static void MateCountFollowsTheOtherFilters()
    {
        var f = new HistoryFilter(Result: RunResult.Victory).ToggleMate("100");
        Check.Equal(3, HistoryList.Count(Runs(), f), "Jo's victories");
    }

    [Test]
    public static void AChoiceThatWouldShowNothingCountsZero()
    {
        var f = new HistoryFilter(Result: RunResult.Unfinished).ToggleMate("400");
        Check.Equal(0, HistoryList.Count(Runs(), f), "Pim never in an unfinished run");
    }

    [Test]
    public static void RowSlotsShowAllUpToThree()
    {
        var run = Run("x", 1, RunResult.Victory, Me, Jo, Sam, Ash);
        var slots = HistoryList.Slots(run);
        Check.Equal(3, slots.Shown.Count, "shown");
        Check.Equal(0, slots.Hidden.Count, "hidden");
    }

    [Test]
    public static void RowSlotsShowTwoAndACountPastThree()
    {
        var run = Run("x", 1, RunResult.Victory, Me, Jo, Sam, Ash, Pim, P("700", "Zed"));
        var slots = HistoryList.Slots(run);
        Check.Equal(2, slots.Shown.Count, "shown");
        Check.Equal(3, slots.Hidden.Count, "hidden");
        Check.Equal("Jo", slots.Shown[0].Name, "first teammate");
    }
}
