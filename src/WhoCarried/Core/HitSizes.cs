namespace WhoCarried.Core;

/// <summary>
/// How big one enemy hit would have been in each version of the turn (see <see cref="TurnKeptOff{TKey}"/>), worked
/// out from the game's figures: Weak undone by dividing by its multipliers, Strength loss by adding back what was
/// taken off (times the hit's multipliers), a teammate's protection by dividing by its multipliers. Where arithmetic
/// can't say (a hit already at 0), the size is null and <c>Tracker</c> asks the game.
/// </summary>
public static class HitSizes
{
    /// <summary>The hit's size in each version (index = KeptKinds mask removed), worked out from the game's
    /// figures; null where arithmetic can't (the real hit is 0 with Strength to add back, or a ×0 multiplier to
    /// remove). [0] is <paramref name="amount"/>.</summary>
    /// <param name="amount">The real hit, before block.</param>
    /// <param name="reductions">Damage-reducing multipliers on the attacker (Weak); those in (0, 1) are undone.</param>
    /// <param name="removed">Strength players took off the attacker.</param>
    /// <param name="multiplier">Product of every multiplier on the hit (the game's), used with Strength.</param>
    /// <param name="protections">Teammates' protective multipliers; those in [0, 1) are undone.</param>
    public static decimal?[] FromFigures(decimal amount, IReadOnlyList<decimal> reductions, decimal removed,
        decimal multiplier, IReadOnlyList<decimal> protections)
    {
        decimal weak = Product(reductions.Where(r => r > 0m && r < 1m));
        decimal protection = Product(protections.Where(p => p >= 0m && p < 1m));
        var sizes = new decimal?[8];
        for (int m = 0; m < 8; m++)
        {
            var kinds = (KeptKinds)m;
            bool s = kinds.HasFlag(KeptKinds.StrengthLoss);
            decimal w = kinds.HasFlag(KeptKinds.Weak) ? weak : 1m;
            decimal p = kinds.HasFlag(KeptKinds.Protection) ? protection : 1m;
            if (w == 0m || p == 0m) sizes[m] = null;
            else if (amount > 0m) sizes[m] = (amount + (s ? removed * multiplier : 0m)) / (w * p);
            else sizes[m] = s && removed > 0m ? null : 0m;
        }
        return sizes;
    }

    private static decimal Product(IEnumerable<decimal> multipliers)
    {
        decimal product = 1m;
        foreach (decimal m in multipliers) product *= m;
        return product;
    }
}
