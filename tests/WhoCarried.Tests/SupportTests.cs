using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class SupportTests
{
    private static readonly PlayerInfo Alice = new(1, "Alice", "Ironclad", "d85a30", "IRONCLAD");
    private static readonly PlayerInfo Bob = new(2, "Bob", "The Silent", "7fff00", "SILENT");
    private static readonly IReadOnlyDictionary<ulong, DefenseTotals> NoDefense = new Dictionary<ulong, DefenseTotals>();

    [Test]
    public static void SupportCountsForTheGiverOnly()
    {
        var s = new RunStats();
        s.RecordSupport(1, 2, SupportKind.Energy, 2);
        s.RecordSupport(1, 2, SupportKind.Energy, 1);
        s.RecordSupport(1, 3, SupportKind.Cards, 3);
        s.RecordSupport(1, 2, SupportKind.Block, 8);
        s.RecordSupport(1, 2, SupportKind.Buffs, 2);
        s.RecordSupport(1, 3, SupportKind.Draws, 4);
        PlayerTotals a = s.Get(1)!;
        Check.Equal(3, a.EnergyGiven, "energy");
        Check.Equal(3, a.CardsGiven, "cards");
        Check.Equal(8, a.BlockGiven, "block");
        Check.Equal(2, a.BuffsGiven, "buffs");
        Check.Equal(4, a.CardsDrawnForTeam, "draws");
        Check.Equal(3, a.Given(SupportKind.Energy), "Given(Energy)");
        Check.Equal(4, a.Given(SupportKind.Draws), "Given(Draws)");
        Check.True(s.Get(2) == null && s.Get(3) == null, "receiving isn't counted");
    }

    [Test]
    public static void HelpingYourselfOrGivingNothingIsntSupport()
    {
        var s = new RunStats();
        s.RecordSupport(1, 1, SupportKind.Energy, 5);
        s.RecordSupport(1, 2, SupportKind.Block, 0);
        s.RecordSupport(1, 2, SupportKind.Block, -3);
        Check.True(s.Get(1) == null, "nothing recorded");
    }

    [Test]
    public static void SupportSurvivesASaveAndLoad()
    {
        string path = Path.Combine(Path.GetTempPath(), "whocarried-tests", Guid.NewGuid().ToString("N"), "current_run.dat");
        var s = new RunStats { RunKey = "SEED:1" };
        s.RecordSupport(1, 2, SupportKind.Block, 12);
        s.RecordSupport(1, 2, SupportKind.Draws, 2);
        RunStatsStore.Save(s, path);
        PlayerTotals loaded = RunStatsStore.Load(path)!.Get(1)!;
        Check.Equal(12, loaded.BlockGiven, "block");
        Check.Equal(2, loaded.CardsDrawnForTeam, "draws");
    }

    [Test]
    public static void StatsSavedBeforeSupportLoadWithNothingGiven()
    {
        string path = Path.Combine(Path.GetTempPath(), "whocarried-tests", Guid.NewGuid().ToString("N"), "current_run.dat");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // What 1.1.0 wrote: no support fields at all.
        File.WriteAllText(path, "{ \"RunKey\": \"SEED:1\", \"Players\": { \"1\": { \"DamageDealt\": 9 } } }");
        PlayerTotals loaded = RunStatsStore.Load(path)!.Get(1)!;
        Check.Equal(9, loaded.DamageDealt, "old stats kept");
        Check.Equal(0, loaded.EnergyGiven + loaded.CardsGiven + loaded.BlockGiven + loaded.BuffsGiven + loaded.CardsDrawnForTeam,
            "support starts at nothing");
    }

    [Test]
    public static void ProtectionIsAKindOfSupportAndReplays()
    {
        var s = new RunStats();
        s.RecordSupport(1, 2, SupportKind.Protection, 18);
        s.RecordSupport(2, 2, SupportKind.Protection, 5);
        Check.Equal(18, s.Get(1)!.DamagePreventedForTeam, "given");
        Check.Equal(18, s.Get(1)!.Given(SupportKind.Protection), "Given");
        Check.True(s.Get(2) == null || s.Get(2)!.DamagePreventedForTeam == 0, "to yourself isn't support");
        string[] log =
        {
            "player 1 = Ash (The Regent) #d85a30",
            "player 2 = Moth (The Silent) #7fff00",
            "[F3 A1] fight start: Cultist",
            "[F3 A1] " + LogReplay.SupportLine("Ash", "Moth", SupportKind.Protection, 18, "GUARDED_POWER"),
        };
        Check.Equal(18, LogReplay.Parse(log).Stats.Get(1)!.DamagePreventedForTeam, "replayed");
    }

    [Test]
    public static void TheGiverIsTheMostDirectOneTheGameGives()
    {
        ulong[] alice = { 1 }, both = { 1, 2 }, nobody = Array.Empty<ulong>();
        Check.Equal((ulong?)3, SupportCredit.Giver(3, 4, alice, 5), "a giver the game named wins");
        Check.Equal((ulong?)4, SupportCredit.Giver(null, 4, alice, 5), "then a turn hook's owner");
        Check.Equal((ulong?)1, SupportCredit.Giver(null, null, alice, 5), "then the one player whose card or potion is working");
        Check.Equal((ulong?)null, SupportCredit.Giver(null, null, both, 5), "two players mid-effect: no guess");
        Check.Equal((ulong?)null, SupportCredit.Giver(null, null, nobody, 5), "nobody mid-effect: the action owner isn't asked");
        Check.Equal((ulong?)5, SupportCredit.Giver(null, null, null, 5), "only when the game can't say who's mid-effect");
        Check.Equal((ulong?)null, SupportCredit.Giver(null, null, null, null), "nothing to go on");
    }

    [Test]
    public static void SupportRowsFollowTheScoreboard()
    {
        var s = new RunStats();
        s.RecordDamage(2, new SourceRef(SourceKind.Card, "NEUTRALIZE", "Neutralize"), 50);
        s.RecordDamage(1, new SourceRef(SourceKind.Card, "BASH", "Bash"), 10);
        s.RecordSupport(1, 2, SupportKind.Energy, 3);
        s.RecordSupport(1, 2, SupportKind.Block, 20);
        s.RecordSupport(2, 1, SupportKind.Cards, 2);
        RecapView v = RecapBuilder.Build(s, new[] { Alice, Bob }, NoDefense, "h");
        Check.Equal(2, v.Support.Count, "one row per player");
        Check.Equal("Bob", v.Support[0].Label, "more damage ranks first, as on the scoreboard");
        Check.Equal(2, v.Support[0].Cards, "Bob's cards");
        Check.Equal("SILENT", v.Support[0].IconKey, "icon");
        SupportRow alice = v.Support[1];
        Check.Equal((3, 0, 20, 0, 0), (alice.Energy, alice.Cards, alice.Block, alice.Buffs, alice.Draws), "Alice's totals");
        Check.True(v.HasSupport, "someone gave something");
    }

    [Test]
    public static void NothingToShowWhenNobodyGaveAnything()
    {
        var solo = new RunStats();
        solo.RecordSupport(1, 1, SupportKind.Energy, 4); // to themselves: not support
        RecapView one = RecapBuilder.Build(solo, new[] { Alice }, NoDefense, "h");
        Check.Equal(1, one.Support.Count, "a lone player still has a row");
        Check.True(!one.HasSupport, "solo: nothing to show");

        RecapView pair = RecapBuilder.Build(new RunStats(), new[] { Alice, Bob }, NoDefense, "h");
        Check.True(!pair.HasSupport, "co-op with no gifts: nothing to show");
    }
}
