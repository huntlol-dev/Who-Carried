namespace WhoCarried.Core;

public sealed class TurnSplit<TKey, TSplit> where TKey : notnull where TSplit : class
{
    private readonly Dictionary<TKey, TSplit> _last;

    public TurnSplit(IEqualityComparer<TKey>? comparer = null) => _last = new Dictionary<TKey, TSplit>(comparer);

    public TSplit? For(TKey victim, TSplit? onThisHit, out bool earlier)
    {
        earlier = false;
        if (onThisHit != null) return _last[victim] = onThisHit;
        if (!_last.TryGetValue(victim, out TSplit? last)) return null;
        earlier = true;
        return last;
    }

    public void TurnStarted() => _last.Clear();
}
