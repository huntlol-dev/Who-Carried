using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class KeptOffTests
{
    [Test]
    public static void StrengthLossOnTwoHitsUsesUpTheBlockBetweenThem()
    {
        var kept = new KeptOff<string>();
        Kept first = kept.Strength("A", block: 10, hp: 50, amount: 0m, removed: 11m, multiplier: 1m, restored: 7m);
        Kept second = kept.Strength("A", block: 10, hp: 50, amount: 0m, removed: 11m, multiplier: 1m, restored: 7m);
        Check.Equal(0, first.Total, "7 into 10 block");
        Check.Equal(10, first.WhatIfBlock, "the block the first hit met");
        Check.Equal(4, second.Total, "7 into the 3 left");
        Check.Equal(3, second.WhatIfBlock, "the block the second hit met, before it");
    }

    [Test]
    public static void WeakOnTwoHitsUsesUpTheBlockBetweenThem()
    {
        // 12 cut to 9, twice, into 14 block: really 9 then 4 past block; unweakened 12 then 10.
        var kept = new KeptOff<string>();
        Check.Equal(0, kept.Weak("A", 14, 50, 9m, new[] { 0.75m }).Total, "both blocked");
        Check.Equal(6, kept.Weak("A", 5, 50, 9m, new[] { 0.75m }).Total, "4 HP really, 10 unweakened");
    }

    [Test]
    public static void ProtectionOnTwoHitsUsesUpTheBlockBetweenThem()
    {
        // 20 halved to 10, twice, into 15 block: really 0 then 5; unprotected 5 then 20.
        var kept = new KeptOff<string>();
        Check.Equal(5, kept.Protection("A", 15, 50, 10m, new[] { 0.5m }, without: 20m).Total, "5 vs 0");
        Check.Equal(15, kept.Protection("A", 5, 50, 10m, new[] { 0.5m }, without: 20m).Total, "20 vs 5");
    }

    [Test]
    public static void EachKindKeepsItsOwnBlock()
    {
        var kept = new KeptOff<string>();
        kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m);
        Check.Equal(10, kept.Weak("A", 10, 50, 3m, new[] { 0.75m }).WhatIfBlock, "Weak's what-if hasn't used any");
    }

    [Test]
    public static void GainingBlockStartsEveryKindAfresh()
    {
        var kept = new KeptOff<string>();
        kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m);
        kept.BlockGained("A");
        Check.Equal(10, kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m).WhatIfBlock, "forgotten");
    }

    [Test]
    public static void AZeroedHitOfUnknownSizeCreditsNothingAndUsesNoBlock()
    {
        var kept = new KeptOff<string>();
        Check.Equal(0, kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: null).Total, "no figure, no credit");
        Check.Equal(10, kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m).WhatIfBlock, "nothing was used");
    }

    [Test]
    public static void AHitNothingShrankLeavesTheWeakBlockAlone()
    {
        var kept = new KeptOff<string>();
        Kept none = kept.Weak("A", 10, 50, 9m, Array.Empty<decimal>());
        Check.Equal(0, none.Shares.Length, "no multipliers, no shares");
    }
}
