using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class HitSizesTests
{
    private static void Sizes(decimal?[] expected, decimal?[] actual)
    {
        Check.Equal(8, actual.Length, "one size per version");
        for (int m = 0; m < 8; m++) Check.Equal(expected[m], actual[m], $"version {m}");
    }

    [Test]
    public static void WeakAndStrengthUndoneTogetherGiveTheBareHit()
    {
        // The spec's 20-damage example: 20 base, 4 Strength taken off, Weak: 12 really.
        Sizes(new decimal?[] { 12m, 16m, 15m, 20m, 12m, 16m, 15m, 20m },
            HitSizes.FromFigures(12m, new[] { 0.75m }, 4m, 0.75m, Array.Empty<decimal>()));
    }

    [Test]
    public static void AZeroHitWithStrengthToAddBackIsUnknown()
    {
        Sizes(new decimal?[] { 0m, 0m, null, null, 0m, 0m, null, null },
            HitSizes.FromFigures(0m, Array.Empty<decimal>(), 11m, 1m, Array.Empty<decimal>()));
    }

    [Test]
    public static void ATimesZeroBuffCantBeUndone()
    {
        // Covered took the hit to 0.
        Sizes(new decimal?[] { 0m, 0m, 0m, 0m, null, null, null, null },
            HitSizes.FromFigures(0m, new[] { 0.75m }, 0m, 0.75m, new[] { 0m }));
    }

    [Test]
    public static void ProtectionIsUndoneOnlyWhereItIsRemoved()
    {
        decimal?[] sizes = HitSizes.FromFigures(6m, Array.Empty<decimal>(), 0m, 0.5m, new[] { 0.5m });
        Check.Equal<decimal?>(12m, sizes[4], "Guarded undone");
        Check.Equal<decimal?>(6m, sizes[1], "no Weak to undo");
    }
}
