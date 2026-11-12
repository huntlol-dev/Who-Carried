using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class RunSummaryTests
{
    private static string TempFile() =>
        Path.Combine(Path.GetTempPath(), "whocarried-tests", Guid.NewGuid().ToString("N"), RunFolders.SummaryFile);

    private static DeckCard Card(string id, int upgrades = 0) => new(id, id, "Attack", "Basic", upgrades);

    private static RunStats StatsWith(string player, int damage)
    {
        var stats = new RunStats();
        stats.Players[player] = new PlayerTotals { DamageDealt = damage };
        return stats;
    }

    private static readonly IReadOnlyDictionary<ulong, DefenseTotals> NoDefense = new Dictionary<ulong, DefenseTotals>();
    private static readonly IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> NoDecks = new Dictionary<ulong, IReadOnlyList<DeckCard>>();

    private static IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> SampleDecks() =>
        new Dictionary<ulong, IReadOnlyList<DeckCard>>
        {
            [7UL] = new List<DeckCard> { Card("Strike"), Card("Strike"), Card("Strike"), Card("Strike", 1), Card("Bash") },
        };

    private static RunSummary Sample()
    {
        var defense = new Dictionary<ulong, DefenseTotals> { [7UL] = new DefenseTotals(120, 45, 9, 70, 310) };
        return RunSummary.From(StatsWith("7", 3578), new RunFacts(43, 6, 4899, "SEED", 3), defense, SampleDecks());
    }

    [Test]
    public static void FromGroupsCopiesOfACard()
    {
        var summary = RunSummary.From(StatsWith("7", 1), null, NoDefense, SampleDecks());
        var deck = summary.Players["7"].Deck;
        Check.Equal(3, deck.Count, "entries");
        Check.Equal("Strike", deck[0].Id, "first id");
        Check.Equal(3, deck[0].Count, "first count");
        Check.Equal(1, deck[1].Upgrades, "second upgrades");
        Check.Equal(1, deck[1].Count, "second count");
        Check.Equal("Bash", deck[2].Id, "third id");
        Check.Equal(1, deck[2].Count, "third count");
    }

    [Test]
    public static void FromTakesDamageFromStatsAndTheRestFromTheGame()
    {
        RunSummary s = Sample();
        var p = s.Players["7"];
        Check.Equal(3578, p.Damage, "damage");
        Check.Equal(120, p.Taken, "taken");
        Check.Equal(45, p.Healed, "healed");
        Check.Equal(9, p.LowestHp, "lowest hp");
        Check.Equal(70, p.LowestHpMax, "lowest hp max");
        Check.Equal(310, p.Gold, "gold");
        Check.Equal(43, s.Floor, "floor");
        Check.Equal(6, s.Ascension, "ascension");
        Check.Equal(4899L, s.Seconds, "seconds");
        Check.Equal(3, s.Act, "act");
    }

    [Test]
    public static void APlayerOnlyInStatsStillGetsAnEntry()
    {
        var summary = RunSummary.From(StatsWith("9", 55), null, NoDefense, NoDecks);
        var p = summary.Players["9"];
        Check.Equal(55, p.Damage, "damage");
        Check.Equal(0, p.Taken, "taken");
        Check.Equal(0, p.Gold, "gold");
        Check.Equal(0, p.Deck.Count, "deck");
    }

    [Test]
    public static void RoundTripKeepsEverything()
    {
        string path = TempFile();
        RunSummary.Save(Sample(), path);
        RunSummary? loaded = RunSummary.Load(path);
        Check.True(loaded != null, "loaded");
        Check.Equal(5, loaded!.Decks()[7UL].Count, "deck size");
        Check.Equal(310, loaded.Defense()[7UL].Gold, "gold");
        Check.Equal(43, loaded.Facts("SEED").Floor, "floor");
        Check.Equal(RunSummary.CurrentFormat, loaded.Format, "format");
    }

    [Test]
    public static void MissingFileLoadsNull()
    {
        Check.True(RunSummary.Load(TempFile()) == null, "missing");
    }

    [Test]
    public static void NullPlayersLoadsEmpty()
    {
        string path = TempFile();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{\"Players\":null}");
        RunSummary? loaded = RunSummary.Load(path);
        Check.True(loaded != null, "loaded");
        Check.Equal(0, loaded!.Defense().Count, "defense");
        Check.Equal(0, loaded.Decks().Count, "decks");
        File.WriteAllText(path, "{\"Players\":{\"7\":{\"Deck\":null},\"8\":null}}");
        RunSummary? second = RunSummary.Load(path);
        Check.Equal(0, second!.Decks()[7UL].Count, "null deck");
        Check.Equal(1, second.Players.Count, "null player dropped");
    }

    [Test]
    public static void BrokenFileLoadsNull()
    {
        string path = TempFile();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ not json");
        Check.True(RunSummary.Load(path) == null, "broken");
    }
}
