using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class StrengthGiftTests
{
    [Test]
    public static void GiftsCountUpToTheAttackersRealStrength()
    {
        var gifts = new[] { ((ulong)2, 3), ((ulong)3, 2) };
        var full = StrengthGift.Scale(gifts, actualStrength: 10);
        Check.Equal(3m, full[0].Strength, "all of Ash's 3");
        Check.Equal(2m, full[1].Strength, "all of Jo's 2");
        var cut = StrengthGift.Scale(gifts, actualStrength: 4);
        Check.Equal(4m, cut.Sum(g => g.Strength), "no more than the 4 they have");
        Check.Near(2.4, (double)cut[0].Strength, "in proportion");
        Check.Equal(0, StrengthGift.Scale(gifts, actualStrength: 0).Count, "no Strength, no gift");
        Check.Equal(0, StrengthGift.Scale(gifts, actualStrength: -2).Count, "below zero, no gift");
    }

    [Test]
    public static void TheBonusIsTheHpTheGiftAdded()
    {
        // 10 base + 3 gifted Strength.
        Check.Equal(3, StrengthGift.Bonus(13m, 3m, 1m, blocked: 0, hpRemoved: 13), "plain");
        Check.Equal(2, StrengthGift.Bonus(13m, 3m, 1m, blocked: 11, hpRemoved: 2), "past block: 2 HP vs 0");
        // Killing blow: the enemy had 2 HP left, and 10 without the gift still removes both.
        Check.Equal(0, StrengthGift.Bonus(13m, 3m, 1m, blocked: 0, hpRemoved: 2), "killing blow");
        Check.Equal(0, StrengthGift.Bonus(13m, 0m, 1m, blocked: 0, hpRemoved: 13), "no gift");
    }

    [Test]
    public static void VulnerableAndStrengthDontClaimTheSameHp()
    {
        // (10 base + 3 gifted) × 1.5 Vulnerable = 19.5 → 19 HP. Without both: 10.
        decimal amount = 19.5m;
        int hp = 19;
        int vulnerable = DebuffBonus.Bonus(amount, 1.5m, blocked: 0, hpRemoved: hp);          // 19 - 13 = 6
        int strength = StrengthGift.Bonus(amount, 3m, multiplier: 1m, blocked: 0, hpRemoved: hp); // Vulnerable left out: 19 - 16 = 3
        Check.Equal(hp - 10, vulnerable + strength, "together they're the whole difference");
        Check.Equal(3, StrengthGift.BonusBesideDebuffs(amount, 3m, 1m, debuffs: 1.5m, debuffClaimed: vulnerable, blocked: 0, hpRemoved: hp),
            "with no block, the joint gain leaves Strength its whole share");
    }

    [Test]
    public static void PastBlockTheyStillNeverClaimMoreThanTheHitRemoved()
    {
        // 20 damage with Vulnerable x1.5 and 6 gifted Strength, into 12 block: 8 HP removed, and without both
        // (20 / 1.5 - 6 = 7.3) nothing gets past the block, so 8 is all they can share.
        int vulnerable = DebuffBonus.Bonus(20m, 1.5m, blocked: 12, hpRemoved: 8);
        int alone = StrengthGift.Bonus(20m, 6m, 1m, blocked: 12, hpRemoved: 8);
        int strength = StrengthGift.BonusBesideDebuffs(20m, 6m, 1m, debuffs: 1.5m, debuffClaimed: vulnerable, blocked: 12, hpRemoved: 8);
        Check.True(vulnerable + alone > 8, "worked out apart, they'd claim more than the hit removed");
        Check.Equal(8, vulnerable + strength, "held to the joint gain");
        Check.Equal(alone, StrengthGift.BonusBesideDebuffs(20m, 6m, 1m, debuffs: 1m, debuffClaimed: 0, blocked: 12, hpRemoved: 8),
            "no debuff bonus, nothing to hold back");
    }
}
