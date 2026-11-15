namespace WhoCarried.Core;

/// <summary>HP kept off one hit, per multiplier (one entry for Strength loss), and the what-if block the hit met.</summary>
public readonly record struct Kept(int[] Shares, int WhatIfBlock)
{
    public int Total => Shares.Sum();
}

/// <summary>
/// The HP that Weak, Strength loss and teammates' protection kept off enemy hits, hit after hit. A real hit that was
/// shrunk leaves more block standing than the full one would have, so each later hit has to be measured against the
/// block the full-size hits would have left (<see cref="WhatIfBlock{TKey}"/>), one of those per kind of what-if.
/// <c>Tracker</c> supplies the game's figures; this works out the HP and keeps that block between hits.
/// </summary>
public sealed class KeptOff<TKey> where TKey : notnull
{
    private readonly WhatIfBlock<TKey> _weak;
    private readonly WhatIfBlock<TKey> _strength;
    private readonly WhatIfBlock<TKey> _protection;

    public KeptOff(IEqualityComparer<TKey>? comparer = null)
    {
        _weak = new WhatIfBlock<TKey>(comparer);
        _strength = new WhatIfBlock<TKey>(comparer);
        _protection = new WhatIfBlock<TKey>(comparer);
    }

    /// <summary>Weak-style debuffs on the attacker, one share per multiplier that shrank the hit.</summary>
    public Kept Weak(TKey blocker, int block, int hp, decimal amount, IReadOnlyList<decimal> reductions)
    {
        int left = _weak.Left(blocker, block);
        int[] shares = DebuffBonus.PreventedShares(amount, reductions, block, hp, left);
        if (reductions.Count > 0) _weak.Hit(blocker, block, amount, DebuffBonus.Unreduced(amount, reductions));
        return new Kept(shares, left);
    }

    /// <summary>Strength an enemy lost to players: one share for the whole loss.</summary>
    public Kept Strength(TKey blocker, int block, int hp, decimal amount, decimal removed, decimal multiplier, decimal? restored)
    {
        int left = _strength.Left(blocker, block);
        int share = DebuffBonus.StrengthPrevented(amount, removed, multiplier, restored, block, hp, left);
        _strength.Hit(blocker, block, amount, Math.Max(amount, DebuffBonus.StrengthBack(amount, removed, multiplier, restored)));
        return new Kept(new[] { share }, left);
    }

    /// <summary>A teammate's protective buffs, one share per multiplier.</summary>
    public Kept Protection(TKey blocker, int block, int hp, decimal amount, IReadOnlyList<decimal> multipliers, decimal? without)
    {
        int left = _protection.Left(blocker, block);
        int[] shares = Core.Protection.Shares(amount, without, multipliers, block, hp, left);
        _protection.Hit(blocker, block, amount, Math.Max(amount, without ?? amount));
        return new Kept(shares, left);
    }

    /// <summary>The player gained block: none of the what-ifs carries over.</summary>
    public void BlockGained(TKey blocker)
    {
        _weak.Forget(blocker);
        _strength.Forget(blocker);
        _protection.Forget(blocker);
    }
}
