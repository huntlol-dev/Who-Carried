using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class TurnKeptOffTests
{
    private static decimal?[] S(params decimal?[] sizes) => sizes;

    private static decimal?[] All(decimal size) => Enumerable.Repeat<decimal?>(size, 8).ToArray();

    private static decimal?[] WeakOn(decimal real, decimal without) =>
        S(real, without, real, without, real, without, real, without);

    private static void Credits(int weak, int strength, int protection, TurnKept kept, string what)
    {
        Check.Equal(weak, kept.Weak, $"{what}: Weak");
        Check.Equal(strength, kept.StrengthLoss, $"{what}: Strength loss");
        Check.Equal(protection, kept.Protection, $"{what}: protection");
    }

    [Test]
    public static void TwoKindsSplitTheirOverlapEvenly()
    {
        var kept = new TurnKeptOff<string>();
        TurnKept hit = kept.Hit("A", "A", block: 0, hp: 50,
            HitSizes.FromFigures(12m, new[] { 0.75m }, 4m, 0.75m, Array.Empty<decimal>()));
        // Exact 4.5 and 3.5: the tie goes to Weak.
        Credits(5, 3, 0, hit, "20 damage cut to 12");
        Check.True(hit.Counted, "every size known");
    }

    [Test]
    public static void ThreeKindsAddUpToTheBareHit()
    {
        // 21 base, Weak, 5 Strength taken off, Guarded ×0.5. Exact 23/6, 17/6, 50/6.
        var kept = new TurnKeptOff<string>();
        TurnKept hit = kept.Hit("A", "A", 0, 100, S(6m, 8m, 7.875m, 10.5m, 12m, 16m, 15.75m, 21m));
        Credits(4, 3, 8, hit, "21 cut to 6");
    }

    [Test]
    public static void AWhatIfDeathCreditsOnlyTheHpThereWas()
    {
        var kept = new TurnKeptOff<string>();
        decimal?[] sizes = S(0m, 0m, 10m, 10m, 0m, 0m, 10m, 10m);
        Credits(0, 10, 0, kept.Hit("A", "A", 0, 15, sizes), "first hit");
        Credits(0, 5, 0, kept.Hit("A", "A", 0, 15, sizes), "second hit: 5 HP left there");
        Credits(0, 0, 0, kept.Hit("A", "A", 0, 15, sizes), "third hit: dead there");
    }

    [Test]
    public static void ACreditIsTakenBackWhenTheyDieAHitLater()
    {
        var kept = new TurnKeptOff<string>();
        decimal?[] sizes = WeakOn(3m, 4m);
        Credits(1, 0, 0, kept.Hit("A", "A", 3, 1, sizes), "dead without Weak, alive really");
        // Really: 3 block gone, the last HP goes now. Without Weak they were already dead.
        Credits(-1, 0, 0, kept.Hit("A", "A", 0, 1, sizes), "dead either way");
    }

    [Test]
    public static void AnotherEnemysHitMeetsTheWeakVersionsBlock()
    {
        var kept = new TurnKeptOff<string>();
        Credits(0, 0, 0, kept.Hit("A", "A", 10, 50, WeakOn(6m, 8m)), "both blocked");
        // Real: 8 into 4 → 4. Without Weak: 8 into 2 → 6.
        TurnKept second = kept.Hit("A", "A", 4, 50, All(8m));
        Credits(2, 0, 0, second, "an unweakened enemy");
        Check.Equal(2, second.WeakBlock, "the block the Weak version had");
        Check.Equal(4, second.StrengthBlock, "the Strength version used what the real one did");
    }

    [Test]
    public static void BlockGainedMidTurnReachesEveryVersion()
    {
        var kept = new TurnKeptOff<string>();
        kept.Hit("A", "A", 10, 50, WeakOn(6m, 8m));
        // Real 4 + 10 gained: real 6 into 14, without Weak 8 into 12.
        TurnKept second = kept.Hit("A", "A", 14, 50, WeakOn(6m, 8m));
        Credits(0, 0, 0, second, "both blocked");
        Check.Equal(12, second.WeakBlock, "the gain reached the Weak version");
    }

    [Test]
    public static void TurnStartedResetsEveryVersion()
    {
        var kept = new TurnKeptOff<string>();
        decimal?[] sizes = S(0m, 0m, 10m, 10m, 0m, 0m, 10m, 10m);
        kept.Hit("A", "A", 0, 15, sizes);
        kept.Hit("A", "A", 0, 15, sizes);
        Credits(0, 0, 0, kept.Hit("A", "A", 0, 15, sizes), "dead there");
        kept.TurnStarted();
        Credits(0, 10, 0, kept.Hit("A", "A", 0, 15, sizes), "full HP again");
    }

    [Test]
    public static void AnUnknownSizeCreditsNothingButStillMovesTheVersions()
    {
        var kept = new TurnKeptOff<string>();
        TurnKept first = kept.Hit("A", "A", 10, 50, S(6m, 8m, null, 8m, 6m, 8m, null, 8m));
        Credits(0, 0, 0, first, "not counted");
        Check.True(!first.Counted, "a size was unknown");
        // Version 2 took the real 6, so it has 4 block like the real one; the Weak versions have 2.
        TurnKept second = kept.Hit("A", "A", 4, 50, All(8m));
        Credits(2, 0, 0, second, "measured from the moved versions");
        Check.Equal(4, second.StrengthBlock, "version 2 took the real size");
        Check.True(second.Counted, "every size known");
    }

    [Test]
    public static void AnUnknownSizeLeavesTheRunningTotalsAlone()
    {
        var kept = new TurnKeptOff<string>();
        // Would be Weak 4.5 / Strength 3.5 if counted.
        decimal?[] unknown = S(12m, 16m, 15m, 20m, 12m, 16m, 15m, null);
        Credits(0, 0, 0, kept.Hit("A", "A", 0, 1000, unknown), "not counted");
        kept.TurnStarted();
        TurnKept hit = kept.Hit("A", "A", 0, 1000, HitSizes.FromFigures(12m, new[] { 0.75m }, 4m, 0.75m, Array.Empty<decimal>()));
        Credits(5, 3, 0, hit, "as if it were the first");
    }

    [Test]
    public static void APetsHitUsesItsOwnersBlock()
    {
        var kept = new TurnKeptOff<string>();
        Credits(0, 0, 0, kept.Hit("A", "pet", 10, 20, WeakOn(6m, 8m)), "the pet's hit blocked");
        // The owner's hit meets the block the pet's versions left: 8 into 4 really, into 2 without Weak.
        Credits(2, 0, 0, kept.Hit("A", "A", 4, 50, All(8m)), "the owner's hit");
    }

    [Test]
    public static void APetsHpIsItsOwn()
    {
        var kept = new TurnKeptOff<string>();
        // The pet dies without Weak; the owner's HP is untouched there.
        kept.Hit("A", "pet", 0, 5, WeakOn(4m, 6m));
        Credits(2, 0, 0, kept.Hit("A", "A", 0, 50, WeakOn(4m, 6m)), "the owner alive in every version");
    }

    [Test]
    public static void AnUnknownSizeOnAPetsHitMovesItsOwnersBlockByTheRealHit()
    {
        var kept = new TurnKeptOff<string>();
        TurnKept pets = kept.Hit("A", "pet", 10, 20, S(6m, null, 6m, null, 6m, null, 6m, null));
        Credits(0, 0, 0, pets, "not counted");
        Check.True(!pets.Counted, "the Weak versions' size was unknown");
        // Every version took the real 6 off the owner's block, so the owner's hit meets 4 everywhere.
        TurnKept owners = kept.Hit("A", "A", 4, 50, All(8m));
        Credits(0, 0, 0, owners, "the owner's hit");
        Check.Equal(4, owners.WeakBlock, "the Weak version's block moved by the real hit");
        Check.True(owners.Counted, "every size known");
    }

    [Test]
    public static void ADeadVersionStaysDeadWhenTheRealHpRises()
    {
        var kept = new TurnKeptOff<string>();
        // 5 HP: really 3 off; without Weak, 6 kills.
        Credits(2, 0, 0, kept.Hit("A", "A", 0, 5, WeakOn(3m, 6m)), "dead without Weak");
        // Healed to 20 before the next hit: the version without Weak is still dead and loses nothing.
        Credits(-4, 0, 0, kept.Hit("A", "A", 0, 20, All(4m)), "the dead version takes nothing");
        kept.TurnStarted();
        Credits(3, 0, 0, kept.Hit("A", "A", 0, 16, WeakOn(3m, 6m)), "alive again next turn");
    }

    [Test]
    public static void RoundingNeverDriftsMoreThanOneFromTheExactShare()
    {
        var kept = new TurnKeptOff<string>();
        decimal?[] sizes = S(12m, 16m, 15m, 20m, 12m, 16m, 15m, 20m);
        int weak = 0, strength = 0;
        for (int n = 1; n <= 50; n++)
        {
            TurnKept hit = kept.Hit("A", "A", 0, 10000, sizes);
            weak += hit.Weak;
            strength += hit.StrengthLoss;
            Check.True(Math.Abs(weak - 4.5m * n) < 1m, $"Weak after {n} hits: {weak}");
            Check.True(Math.Abs(strength - 3.5m * n) < 1m, $"Strength loss after {n} hits: {strength}");
            Check.Equal(8 * n, weak + strength + 0, $"all three add up after {n} hits");
        }
        Check.Equal(225, weak, "Weak total");
        Check.Equal(175, strength, "Strength loss total");
    }

    [Test]
    public static void OfNamesOneKind()
    {
        var kept = new TurnKept(1, 2, 3, 0, 0, 0, true);
        Check.Equal(1, kept.Of(KeptKinds.Weak), "Weak");
        Check.Equal(2, kept.Of(KeptKinds.StrengthLoss), "Strength loss");
        Check.Equal(3, kept.Of(KeptKinds.Protection), "protection");
        bool threw = false;
        try { kept.Of(KeptKinds.All); }
        catch (ArgumentOutOfRangeException) { threw = true; }
        Check.True(threw, "All is not one kind");
    }
}
