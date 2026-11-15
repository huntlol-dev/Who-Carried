namespace WhoCarried.Core;

/// <summary>
/// Damage a teammate's buff kept off a player (Covered, Guarded): the HP the hit would have removed without those buffs,
/// minus what it removes, after block and up to the player's HP. Pure arithmetic; the game layer finds the buffs.
/// </summary>
public static class Protection
{
    /// <summary>The hit without the protective multipliers; null when one is ×0 and can't be divided back out.</summary>
    public static decimal? Undo(decimal amount, IReadOnlyList<decimal> multipliers)
    {
        decimal product = 1m;
        foreach (decimal m in multipliers)
        {
            if (m <= 0m) return null;
            if (m < 1m) product *= m;
        }
        return amount / product;
    }

    /// <summary>
    /// What the protection kept off, shared between the multipliers: by how much each shrank the hit (logarithm), or,
    /// when any is ×0, evenly between the ×0 ones. Share i goes with multiplier i. All zero when
    /// <paramref name="without"/> is unknown.
    /// </summary>
    /// <param name="whatIfBlock">Block the unprotected hit would have met, if less than <paramref name="block"/>.</param>
    public static int[] Shares(decimal amount, decimal? without, IReadOnlyList<decimal> multipliers, int block, int hpCap,
                               int? whatIfBlock = null)
    {
        if (without is not decimal full || full <= amount) return new int[multipliers.Count];
        int kept = DebuffBonus.HpDifference(full, amount, block, hpCap, whatIfBlock);
        bool anyZero = multipliers.Any(m => m <= 0m);
        List<decimal> weights = multipliers
            .Select(m => anyZero ? (m <= 0m ? 1m : 0m) : m > 0m && m < 1m ? (decimal)-Math.Log((double)m) : 0m)
            .ToList();
        return DebuffBonus.SplitIndexed(kept, weights);
    }
}
