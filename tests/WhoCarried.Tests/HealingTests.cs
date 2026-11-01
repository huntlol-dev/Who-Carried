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
}
