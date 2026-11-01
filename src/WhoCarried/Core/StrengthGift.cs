namespace WhoCarried.Core;

/// <summary>
/// Strength one player gave another, and the HP it added to their attacks: bonus damage for the giver, like the
/// extra damage their Vulnerable sets up. Pure arithmetic; the game layer keeps the ledger.
/// </summary>
public static class StrengthGift
{
    /// <summary>
    /// Gifts as they count on this hit: all of them while the attacker has at least that much Strength, scaled down in
    /// proportion when they have less, none at 0 or below.
    /// </summary>
    public static IReadOnlyList<(ulong Giver, decimal Strength)> Scale(IReadOnlyList<(ulong Giver, int Strength)> gifts, int actualStrength)
    {
        int total = gifts.Where(g => g.Strength > 0).Sum(g => g.Strength);
        if (total <= 0 || actualStrength <= 0) return Array.Empty<(ulong, decimal)>();
        decimal scale = Math.Min(1m, (decimal)actualStrength / total);
        return gifts.Where(g => g.Strength > 0).Select(g => (g.Giver, g.Strength * scale)).ToList();
    }

    /// <summary>
    /// Extra HP the gifted Strength added: HP removed minus HP the hit would have removed with the gift × the
    /// hit's other multipliers taken off, after the same block. Killing blows get only what the gift made the difference for.
    /// </summary>
    /// <param name="amount">The hit's final damage, before block.</param>
    /// <param name="multiplier">The hit's multipliers, less the debuffs whose own bonus is credited.</param>
    public static int Bonus(decimal amount, decimal gifted, decimal multiplier, int blocked, int hpRemoved)
    {
        if (amount <= 0m || gifted <= 0m || hpRemoved <= 0) return 0;
        decimal without = Math.Max(0m, amount - gifted * multiplier);
        int hpWithout = Math.Min((int)Math.Max(without - blocked, 0m), hpRemoved);
        return Math.Max(0, hpRemoved - hpWithout);
    }

    /// <summary>
    /// <see cref="Bonus"/> on a hit whose debuffs (Vulnerable) are credited a bonus too, held to what's left of the two's
    /// joint gain once theirs is taken. Each claim is worked out after block on its own, so past block the two could
    /// otherwise add up to more than the hit removed.
    /// </summary>
    /// <param name="debuffs">The product of the multipliers of the debuffs credited on this hit (1 if none).</param>
    /// <param name="debuffClaimed">The HP those debuffs were credited on this hit, all players' shares together.</param>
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
