namespace WhoCarried.Core;

/// <summary>
/// Who a kind of damage kept off goes to when a hit doesn't carry that kind. <see cref="TurnKeptOff{TKey}"/> can give a
/// kind a share on such a hit: an earlier, weakened hit left more block standing really than in the version without
/// it, so this plain hit costs more there. Per key (the one whose block is used, so a pet and its owner share one), this keeps the last split of the kind's appliers seen this turn
/// (one instance per kind), and hands it back for a hit that has none of its own.
/// </summary>
public sealed class TurnSplit<TKey, TSplit> where TKey : notnull where TSplit : class
{
    private readonly Dictionary<TKey, TSplit> _last;

    public TurnSplit(IEqualityComparer<TKey>? comparer = null) => _last = new Dictionary<TKey, TSplit>(comparer);

    /// <summary>
    /// The split to use for <paramref name="victim"/>'s hit: <paramref name="onThisHit"/> (remembered) when the hit has
    /// one, else the last one seen this turn, else null. <paramref name="earlier"/> says it came from an earlier hit.
    /// </summary>
    public TSplit? For(TKey victim, TSplit? onThisHit, out bool earlier)
    {
        earlier = false;
        if (onThisHit != null) return _last[victim] = onThisHit;
        if (!_last.TryGetValue(victim, out TSplit? last)) return null;
        earlier = true;
        return last;
    }

    /// <summary>A turn starts: what was applied before is forgotten.</summary>
    public void TurnStarted() => _last.Clear();
}
