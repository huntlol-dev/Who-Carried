using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class ProtectionTests
{
    [Test]
    public static void GuardedHalvesTheHitAndIsCreditedTheOtherHalf()
    {
        Check.Equal<decimal?>(20m, Protection.Undo(10m, new[] { 0.5m }), "the hit without Guarded");
        Check.Equal(10, Protection.Shares(10m, 20m, new[] { 0.5m }, block: 0, hpCap: 50)[0], "10 kept off");
    }

    [Test]
    public static void OnlyHpCountsAfterBlockAndUpToTheirHp()
    {
        Check.Equal(5, Protection.Shares(10m, 20m, new[] { 0.5m }, block: 15, hpCap: 50)[0], "15 block: 5 HP vs 0");
        Check.Equal(2, Protection.Shares(10m, 20m, new[] { 0.5m }, block: 0, hpCap: 12)[0], "12 HP left: 12 vs 10");
    }

    [Test]
    public static void CoveredTakesTheWholeHitWhenItsStartIsKnown()
    {
        Check.True(Protection.Undo(0m, new[] { 0m }) == null, "x0 can't be divided back");
        Check.Equal(18, Protection.Shares(0m, 18m, new[] { 0m }, block: 0, hpCap: 50)[0], "all 18");
        Check.Equal(0, Protection.Shares(0m, null, new[] { 0m }, block: 0, hpCap: 50)[0], "unknown start: nothing");
    }

    [Test]
    public static void SeveralProtectorsShareByHowMuchEachShrankIt()
    {
        int[] zero = Protection.Shares(0m, 18m, new[] { 0m, 0.5m }, block: 0, hpCap: 50);
        Check.Equal(18, zero[0], "x0 takes it all");
        Check.Equal(0, zero[1], "x0.5 gets none beside x0");
        int[] two = Protection.Shares(5m, 20m, new[] { 0.5m, 0.5m }, block: 0, hpCap: 50);
        Check.Equal(15, two.Sum(), "adds up");
        Check.Equal(8, two[0], "tie: the earlier gets the odd point");
    }
}
