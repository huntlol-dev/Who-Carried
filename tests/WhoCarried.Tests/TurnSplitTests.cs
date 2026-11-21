using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class TurnSplitTests
{
    [Test]
    public static void AHitWithAppliersUsesAndRemembersThem()
    {
        var split = new TurnSplit<string, string>();
        Check.Equal("Ash's Weak", split.For("A", "Ash's Weak", out bool earlier), "this hit's");
        Check.True(!earlier, "not from an earlier hit");
        Check.Equal("Ash's Weak", split.For("A", null, out earlier), "a hit without any: the earlier one's");
        Check.True(earlier, "from an earlier hit");
    }

    [Test]
    public static void TheLatestSplitWins()
    {
        var split = new TurnSplit<string, string>();
        split.For("A", "Ash's Weak", out _);
        split.For("A", "Moth's Weak", out _);
        Check.Equal("Moth's Weak", split.For("A", null, out _), "the last hit's");
    }

    [Test]
    public static void EachVictimHasItsOwn()
    {
        var split = new TurnSplit<string, string>();
        split.For("A", "Ash's Weak", out _);
        Check.True(split.For("B", null, out bool earlier) == null, "nothing seen for B");
        Check.True(!earlier, "nothing to come from");
    }

    [Test]
    public static void ANewTurnForgetsThem()
    {
        var split = new TurnSplit<string, string>();
        split.For("A", "Ash's Weak", out _);
        split.TurnStarted();
        Check.True(split.For("A", null, out _) == null, "forgotten");
    }
}
