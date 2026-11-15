using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class WhatIfBlockTests
{
    [Test]
    public static void ABiggerFirstHitWouldHaveUsedTheBlockTheSecondHitMeets()
    {
        // Two hits of 7 taken to 0, into 10 block: the first would have left 3.
        var blocks = new WhatIfBlock<string>();
        Check.Equal(10, blocks.Left("ann", 10), "nothing used yet");
        blocks.Hit("ann", block: 10, amount: 0m, without: 7m);
        Check.Equal(3, blocks.Left("ann", 10), "7 of the 10 would be gone");
        blocks.Hit("ann", block: 10, amount: 0m, without: 7m);
        Check.Equal(0, blocks.Left("ann", 10), "and the rest after the second");
    }

    [Test]
    public static void AHitThatLandsUsesRealBlockToo()
    {
        // 11.25 cut to 3 into 10 block: 7 really left, none in the what-if.
        var blocks = new WhatIfBlock<string>();
        blocks.Hit("ann", block: 10, amount: 3m, without: 11.25m);
        Check.Equal(0, blocks.Left("ann", 7), "the bigger hit would have taken all 10");

        // 6 cut to 3 into 10 block: 7 really left, 4 in the what-if.
        var smaller = new WhatIfBlock<string>();
        smaller.Hit("ann", block: 10, amount: 3m, without: 6m);
        Check.Equal(4, smaller.Left("ann", 7), "3 more would be gone");
    }

    [Test]
    public static void BlockThatIsNotWhatTheLastHitLeftStartsAfresh()
    {
        var blocks = new WhatIfBlock<string>();
        blocks.Hit("ann", block: 10, amount: 0m, without: 7m);
        Check.Equal(12, blocks.Left("ann", 12), "something else changed the block");
    }

    [Test]
    public static void GainingBlockStartsAfresh()
    {
        var blocks = new WhatIfBlock<string>();
        blocks.Hit("ann", block: 10, amount: 0m, without: 7m);
        blocks.Forget("ann");
        Check.Equal(10, blocks.Left("ann", 10), "a new turn's block, by chance the same number");
    }

    [Test]
    public static void EachPlayerHasTheirOwnBlock()
    {
        var blocks = new WhatIfBlock<string>();
        blocks.Hit("ann", block: 10, amount: 0m, without: 7m);
        Check.Equal(10, blocks.Left("bob", 10), "bob's is untouched");
    }

    [Test]
    public static void StrengthLossOnTheSecondHitCountsWhatGetsPastTheUsedBlock()
    {
        // Second hit of 7 taken to 0; 10 block on screen, 3 left in the what-if.
        Check.Equal(4, DebuffBonus.StrengthPrevented(0m, 11m, 1m, restored: 7m, block: 10, hpCap: 50, whatIfBlock: 3), "7 into 3");
        // A hit that lands: 3 into 7 real block, 11.25 into none.
        Check.Equal(11, DebuffBonus.StrengthPrevented(3m, 11m, 0.75m, restored: null, block: 7, hpCap: 50, whatIfBlock: 0), "11 vs 0");
    }

    [Test]
    public static void StrengthBackIsTheHitWithItsStrengthReturned()
    {
        Check.Equal(11.25m, DebuffBonus.StrengthBack(3m, 11m, 0.75m, restored: null), "3 + 11 x 0.75");
        Check.Equal(7m, DebuffBonus.StrengthBack(0m, 11m, 1m, restored: 7m), "a zeroed hit: the game's own figure");
        Check.Equal(0m, DebuffBonus.StrengthBack(0m, 11m, 1m, restored: null), "a zeroed hit of unknown size");
    }

    [Test]
    public static void WeakOnTheSecondHitCountsWhatGetsPastTheUsedBlock()
    {
        // 12 cut to 9 by Weak; 10 block on screen, 2 left in the what-if: 0 HP really, 10 without Weak.
        Check.Equal(10, DebuffBonus.PreventedShares(9m, new[] { 0.75m }, block: 10, hpCap: 50, whatIfBlock: 2)[0], "12 into 2");
        Check.Equal(12m, DebuffBonus.Unreduced(9m, new[] { 0.75m }), "9 / 0.75");
        Check.Equal(9m, DebuffBonus.Unreduced(9m, new[] { 1.5m }), "nothing shrank it");
    }

    [Test]
    public static void ProtectionOnTheSecondHitCountsWhatGetsPastTheUsedBlock()
    {
        // 20 halved to 10; 15 block on screen, 5 left in the what-if: 0 HP really, 15 without the buff.
        Check.Equal(15, Protection.Shares(10m, 20m, new[] { 0.5m }, block: 15, hpCap: 50, whatIfBlock: 5)[0], "20 into 5");
    }
}
