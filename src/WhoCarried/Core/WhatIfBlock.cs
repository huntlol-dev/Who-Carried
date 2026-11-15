namespace WhoCarried.Core;

/// <summary>
/// The block a player would have left if an enemy's hits had come at their full size (without Weak, with its Strength
/// back, without a teammate's Covered). A real hit that was shrunk leaves more block standing than the full one would
/// have, so the later hits of the same attack, or of the next enemy, would have met less block than is on screen.
/// Measuring every hit against the block on screen credits too little: two hits of 7 taken to 0 into 10 block would
/// have cost 4 HP, not 0. One of these per kind of what-if, since each asks about a different full size.
/// </summary>
public sealed class WhatIfBlock<TKey> where TKey : notnull
{
    /// <summary>Block the full-size hits would have used beyond what the real ones did, and the real block they left.</summary>
    private readonly Dictionary<TKey, (int Used, int Block)> _used;

    public WhatIfBlock(IEqualityComparer<TKey>? comparer = null) => _used = new(comparer);

    /// <summary>
    /// Of <paramref name="block"/> on screen, how much the what-if still has. All of it when the block isn't what the
    /// last hit left: something else changed it, and what was used no longer applies.
    /// </summary>
    public int Left(TKey who, int block) =>
        _used.TryGetValue(who, out (int Used, int Block) last) && last.Block == block ? Math.Max(0, block - last.Used) : block;

    /// <summary>A hit of <paramref name="amount"/> is about to meet <paramref name="block"/>; it would have been <paramref name="without"/>.</summary>
    public void Hit(TKey who, int block, decimal amount, decimal without)
    {
        int after = Math.Max(0, block - (int)Math.Max(amount, 0m));
        int whatIfAfter = Math.Max(0, Left(who, block) - (int)Math.Max(without, 0m));
        _used[who] = (Math.Max(0, after - whatIfAfter), after);
    }

    /// <summary>The player gained block: a new turn's block, or more on top. What was used is forgotten.</summary>
    public void Forget(TKey who) => _used.Remove(who);
}
