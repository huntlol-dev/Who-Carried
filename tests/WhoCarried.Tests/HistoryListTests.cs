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

    [Test]
    public static void TopDealerPastTheSlotsTakesTheLastOne()
    {
        var top = P("600", "Zed", 900);
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 100), P("2", "A", 200), P("3", "B", 300), P("4", "C", 250), top, P("7", "D", 50));
        var slots = HistoryList.Slots(run);
        Check.Equal("A,Zed", string.Join(",", slots.Shown.Select(p => p.Name)), "first teammate, then the top dealer");
        Check.Equal("B,C,D", string.Join(",", slots.Hidden.Select(p => p.Name)), "the rest, in order");
    }

    [Test]
    public static void TopDealerAlreadyInASlotChangesNothing()
    {
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 100), P("2", "A", 900), P("3", "B", 300), P("4", "C", 250), P("5", "D", 50));
        var slots = HistoryList.Slots(run);
        Check.Equal("A,B", string.Join(",", slots.Shown.Select(p => p.Name)), "shown");
        Check.Equal("C,D", string.Join(",", slots.Hidden.Select(p => p.Name)), "hidden");
    }

    [Test]
    public static void YouOnTopChangesNothing()
    {
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 999), P("2", "A", 200), P("3", "B", 300), P("4", "C", 250), P("5", "D", 50));
        Check.Equal("A,B", string.Join(",", HistoryList.Slots(run).Shown.Select(p => p.Name)), "shown");
    }

    [Test]
    public static void NobodyDealtDamageChangesNothing()
    {
        var run = Run("x", 1, RunResult.Defeat, P("1", "Me", 0), P("2", "A", 0), P("3", "B", 0), P("4", "C", 0), P("5", "D", 0));
        Check.Equal("A,B", string.Join(",", HistoryList.Slots(run).Shown.Select(p => p.Name)), "shown");
    }

    [Test]
    public static void TopDealerIsMatchedByPositionNotValue()
    {
        // Two players equal by value; the later one is not the top (MaxBy keeps the first of a tie).
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 100), P("2", "A", 200), P("9", "Twin", 900), P("4", "C", 250), P("9", "Twin", 900));
        var slots = HistoryList.Slots(run);
        Check.Equal(2, slots.Shown.Count, "shown");
        Check.Equal(2, slots.Hidden.Count, "hidden");
        Check.True(ReferenceEquals(slots.Shown[1], run.Players[2]), "the first twin is already in a slot and stays");
        Check.True(ReferenceEquals(slots.Hidden[1], run.Players[4]), "the second twin stays hidden");
    }

    private static RunEntry Dated(string folder, DateTime started, int floor = 10, int? asc = null, RunResult result = RunResult.Victory) =>
        new(folder, folder, started, started, result, new[] { Me }, floor, asc, 100, true, true, "", "", "", 0);

    [Test]
    public static void SortByStartedBothWays()
    {
        var runs = new[] { Dated("b", new DateTime(2026, 6, 2)), Dated("c", new DateTime(2026, 6, 3)), Dated("a", new DateTime(2026, 6, 1)) };
        Check.Equal("c,b,a", Names(HistoryList.Sort(runs, HistorySort.Started, true)), "newest first");
        Check.Equal("a,b,c", Names(HistoryList.Sort(runs, HistorySort.Started, false)), "oldest first");
    }

    [Test]
    public static void SortByFloorTiesGoNewestFirst()
    {
        var runs = new[]
        {
            Dated("a", new DateTime(2026, 6, 1), 20), Dated("b", new DateTime(2026, 6, 2), 20),
            Dated("c", new DateTime(2026, 6, 3), 30), Dated("d", new DateTime(2026, 6, 4), 5),
        };
        Check.Equal("c,b,a,d", Names(HistoryList.Sort(runs, HistorySort.Floor, true)), "high first");
        Check.Equal("d,b,a,c", Names(HistoryList.Sort(runs, HistorySort.Floor, false)), "low first");
    }

    [Test]
    public static void RunsWithoutAValueSortLastBothWays()
    {
        var runs = new[]
        {
            Dated("none", new DateTime(2026, 6, 9), 0, null, RunResult.Unreadable),
            Dated("a5", new DateTime(2026, 6, 1), 10, 5), Dated("a9", new DateTime(2026, 6, 2), 10, 9),
            Dated("noasc", new DateTime(2026, 6, 8), 10, null),
        };
        Check.Equal("a9,a5,none,noasc", Names(HistoryList.Sort(runs, HistorySort.Ascension, true)), "asc high first");
        Check.Equal("a5,a9,none,noasc", Names(HistoryList.Sort(runs, HistorySort.Ascension, false)), "asc low first");
        Check.Equal("noasc,a9,a5,none", Names(HistoryList.Sort(runs, HistorySort.Floor, true)), "floor high first");
        Check.Equal("noasc,a9,a5,none", Names(HistoryList.Sort(runs, HistorySort.Floor, false)), "floor ties newest first");
    }

    [Test]
    public static void NoTopPlayerWhenNobodyDealtDamage()
    {
        var run = Run("x", 1, RunResult.Defeat, P("1", "A", 0), P("2", "B", 0));
        Check.True(run.Top == null, "no top at 0 damage");
    }

    [Test]
    public static void SortByTeamDamage()
    {
        var day = new DateTime(2026, 6, 1);
        RunEntry Team(string name, int days, params RunPlayer[] players) =>
            new(name, name, day.AddDays(days), day.AddDays(days), RunResult.Defeat, players, 10, null, 100, true, true, "", "", "", 0);
        var runs = new[]
        {
            Team("big", 0, P("1", "A", 600), P("2", "B", 400)),       // 1000, top 60%
            Team("carried", 1, P("1", "A", 90), P("2", "B", 10)),     // 100, top 90%
            Team("solo", 2, P("1", "A", 5000)),                         // 5000, no top
            Team("none", 3),                                            // 0, no top
        };
        Check.Equal("solo,big,carried,none", Names(HistoryList.Sort(runs, HistorySort.TeamDamage, true)), "team high first");
        Check.Equal("none,carried,big,solo", Names(HistoryList.Sort(runs, HistorySort.TeamDamage, false)), "team low first");
    }

    [Test]
    public static void GroupOfUsesCalendarDates()
    {
        var today = new DateTime(2026, 11, 9, 12, 0, 0);
        Check.Equal(new DateGroup(DateGroupKind.Today), HistoryList.GroupOf(new DateTime(2026, 11, 9, 0, 1, 0), today), "today");
        Check.Equal(new DateGroup(DateGroupKind.Yesterday), HistoryList.GroupOf(new DateTime(2026, 11, 8, 23, 59, 0), today), "yesterday");
        Check.Equal(new DateGroup(DateGroupKind.Last7Days), HistoryList.GroupOf(new DateTime(2026, 11, 7, 10, 0, 0), today), "7 Nov");
        Check.Equal(new DateGroup(DateGroupKind.Last7Days), HistoryList.GroupOf(new DateTime(2026, 11, 3, 10, 0, 0), today), "3 Nov");
        Check.Equal(new DateGroup(DateGroupKind.Month, 2026, 11), HistoryList.GroupOf(new DateTime(2026, 11, 2, 10, 0, 0), today), "2 Nov");
        Check.Equal(new DateGroup(DateGroupKind.Month, 2026, 10), HistoryList.GroupOf(new DateTime(2026, 10, 31, 10, 0, 0), today), "31 Oct");
        Check.Equal(new DateGroup(DateGroupKind.Month, 2025, 12), HistoryList.GroupOf(new DateTime(2025, 12, 31, 10, 0, 0), today), "31 Dec 2025");
        Check.Equal(new DateGroup(DateGroupKind.Today), HistoryList.GroupOf(new DateTime(2026, 11, 10, 10, 0, 0), today), "future");
    }

    [Test]
    public static void SelectKeepsAVisibleSelection() =>
        Check.Equal("r02", HistoryList.Select(Runs(), "r02"), "kept");

    [Test]
    public static void SelectMovesToTheFirstVisible()
    {
        Check.Equal("r01", HistoryList.Select(Runs(), "gone"), "unknown");
        Check.Equal("r01", HistoryList.Select(Runs(), null), "none selected");
    }

    [Test]
    public static void SelectOfNothingIsNull() =>
        Check.True(HistoryList.Select(new List<RunEntry>(), "r02") == null, "null");
}
