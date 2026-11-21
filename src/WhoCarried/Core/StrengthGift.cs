namespace WhoCarried.Core;

public static class StrengthGift
{
    public static IReadOnlyList<(ulong Giver, decimal Strength)> Scale(IReadOnlyList<(ulong Giver, int Strength)> gifts, int actualStrength)
    {
        int total = gifts.Where(g => g.Strength > 0).Sum(g => g.Strength);
        if (total <= 0 || actualStrength <= 0) return Array.Empty<(ulong, decimal)>();
        decimal scale = Math.Min(1m, (decimal)actualStrength / total);
        return gifts.Where(g => g.Strength > 0).Select(g => (g.Giver, g.Strength * scale)).ToList();
    }

    public static int Bonus(decimal amount, decimal gifted, decimal multiplier, int blocked, int hpRemoved)
    {
        if (amount <= 0m || gifted <= 0m || hpRemoved <= 0) return 0;
        decimal without = Math.Max(0m, amount - gifted * multiplier);
        int hpWithout = Math.Min((int)Math.Max(without - blocked, 0m), hpRemoved);
        return Math.Max(0, hpRemoved - hpWithout);
    }

    public static int BonusBesideDebuffs(decimal amount, decimal gifted, decimal multiplier, decimal debuffs, int debuffClaimed,
                                         int blocked, int hpRemoved)
    {
        int alone = Bonus(amount, gifted, multiplier, blocked, hpRemoved);
        if (alone <= 0 || debuffClaimed <= 0 || debuffs <= 0m) return alone;
        decimal withoutBoth = Math.Max(0m, amount / debuffs - gifted * multiplier);
        int joint = hpRemoved - Math.Min((int)Math.Max(withoutBoth - blocked, 0m), hpRemoved);
        return Math.Max(0, Math.Min(alone, joint - debuffClaimed));
    }
}
