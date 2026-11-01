using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class HealingTests
{
    [Test]
    public static void OnlyMissingHpIsRestored()
    {
        Check.Equal(12, Healing.Restored(12m, 30, 80), "all of it");
        Check.Equal(5, Healing.Restored(20m, 75, 80), "up to max HP");
        Check.Equal(0, Healing.Restored(20m, 80, 80), "already full");
        Check.Equal(0, Healing.Restored(0m, 10, 80), "nothing");
        Check.Equal(3, Healing.Restored(3.9m, 10, 80), "whole HP, like the game");
    }

    [Test]
    public static void HealingIsAKindOfSupportAndReplays()
    {
        var s = new RunStats();
        s.RecordSupport(1, 2, SupportKind.Healing, 12);
        Check.Equal(12, s.Get(1)!.HpHealedForTeam, "given");
        Check.Equal(12, s.Get(1)!.Given(SupportKind.Healing), "Given");
        string[] log =
        {
            "player 1 = Ash (The Regent) #d85a30",
            "player 2 = Moth (The Silent) #7fff00",
            "[F3 A1] " + LogReplay.SupportLine("Ash", "Moth", SupportKind.Healing, 12, "BLOOD_POTION"),
        };
        Check.Equal(12, LogReplay.Parse(log).Stats.Get(1)!.HpHealedForTeam, "replayed, even outside a fight");
    }

    [Test]
    public static void APetsHealWhileTheFightEndsDoesntLand()
    {
        Check.True(Healing.Lands(isPlayer: true, fightEnding: true), "a player is still healed");
        Check.True(Healing.Lands(isPlayer: false, fightEnding: false), "a pet mid-fight");
        Check.True(!Healing.Lands(isPlayer: false, fightEnding: true), "the game skips a pet's heal as the fight ends");
    }

    [Test]
    public static void StackedRegenIsSharedByWhoPutTheStacksOn()
    {
        Check.Equal("5,3", string.Join(",", Healing.Split(8, new[] { 5, 3 }, totalStacks: 8)), "two players' stacks");
        Check.Equal("3", string.Join(",", Healing.Split(8, new[] { 3 }, totalStacks: 8)), "nobody's 5 stacks earn nobody");
        Check.Equal("4,2", string.Join(",", Healing.Split(6, new[] { 5, 3 }, totalStacks: 8)), "missing HP caps it, still by stacks");
        Check.Equal("0", string.Join(",", Healing.Split(8, new[] { 0 }, totalStacks: 8)), "no player stacks left");
    }

    [Test]
    public static void ARunningCardDoesntEarnARevive()
    {
        Check.True(SupportCredit.Giver(null, null, new ulong[] { 1 }, null) == 1, "a heal during Ash's card is Ash's");
        Check.True(SupportCredit.Giver(null, null, new ulong[] { 1 }, null, cardsCount: false) == null, "a revive isn't");
        Check.True(SupportCredit.Giver(null, null, null, 1, cardsCount: false) == null, "nor the running action's player");
        Check.True(SupportCredit.Giver(2, null, new ulong[] { 1 }, null, cardsCount: false) == 2, "a named giver still counts");
        Check.True(SupportCredit.Giver(null, 3, new ulong[] { 1 }, null, cardsCount: false) == 3, "so does a turn effect");
    }
}
