namespace WhoCarried.Core;

public sealed class TieTurns
{
    private int _turn;

    public int[] Split(int amount, IReadOnlyList<decimal> weights)
    {
        int n = weights.Count;
        var shares = new int[n];
        decimal total = weights.Sum(w => Math.Max(0m, w));
        if (n == 0 || amount <= 0 || total <= 0m) return shares;

        int first = _turn % n;
        List<decimal> inTurn = Enumerable.Range(0, n).Select(i => Math.Max(0m, weights[(first + i) % n])).ToList();
        int[] points = DebuffBonus.SplitIndexed(amount, inTurn);

        decimal[] exact = inTurn.Select(w => w * amount / total).ToArray();
        decimal[] fraction = exact.Select(e => e - Math.Floor(e)).ToArray();
        bool[] spare = Enumerable.Range(0, n).Select(i => points[i] > Math.Floor(exact[i])).ToArray();
        int lastTieWinner = -1;
        for (int i = 0; i < n; i++)
            if (spare[i] && Enumerable.Range(0, n).Any(j => !spare[j] && fraction[j] == fraction[i]))
                lastTieWinner = i;
        if (lastTieWinner >= 0) _turn = ((first + lastTieWinner) % n + 1) % n;

        for (int i = 0; i < n; i++) shares[(first + i) % n] = points[i];
        return shares;
    }

    public void Reset() => _turn = 0;
}

public sealed class TieTurnsByKey<TKey> where TKey : notnull
{
    private readonly List<TKey> _order = new();
    private readonly TieTurns _ties = new();

    public int[] Split(int amount, IReadOnlyList<(TKey Key, decimal Weight)> parts)
    {
        foreach ((TKey key, _) in parts)
            if (!_order.Contains(key)) _order.Add(key);
        var weights = new decimal[_order.Count];
        foreach ((TKey key, decimal weight) in parts) weights[_order.IndexOf(key)] += Math.Max(0m, weight);
        int[] byOrder = _ties.Split(amount, weights);

        var shares = new int[parts.Count];
        var paid = new HashSet<TKey>();
        for (int i = 0; i < parts.Count; i++)
            if (paid.Add(parts[i].Key)) shares[i] = byOrder[_order.IndexOf(parts[i].Key)];
        return shares;
    }
}
