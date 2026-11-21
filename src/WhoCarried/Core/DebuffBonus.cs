namespace WhoCarried.Core;

public static class DebuffBonus
{
    public static int HpLoss(decimal amount, int block, int hpCap) =>
        hpCap <= 0 ? 0 : Math.Min((int)Math.Max(amount - block, 0m), hpCap);

    public static int HpDifference(decimal more, decimal less, int block, int hpCap) =>
        Math.Max(0, HpLoss(more, block, hpCap) - HpLoss(less, block, hpCap));

    public static int Bonus(decimal modifiedAmount, decimal multiplier, int blocked, int hpRemoved) =>
        Bonuses(modifiedAmount, new[] { multiplier }, blocked, hpRemoved)[0];

    public static int[] Bonuses(decimal modifiedAmount, IReadOnlyList<decimal> multipliers, int blocked, int hpRemoved)
    {
        var none = new int[multipliers.Count];
        if (modifiedAmount <= 0m || hpRemoved <= 0) return none;
        decimal product = 1m;
        foreach (decimal m in multipliers)
            if (m > 1m) product *= m;
        if (product <= 1m) return none;
        decimal without = modifiedAmount / product;
        int hpWithout = Math.Min((int)Math.Max(without - blocked, 0m), hpRemoved);
        int extra = Math.Max(0, hpRemoved - hpWithout);
        return SplitIndexed(extra, multipliers.Select(m => m > 1m ? (decimal)Math.Log((double)m) : 0m).ToList());
    }

    public static IReadOnlyDictionary<ulong, int> Split(int amount, IReadOnlyList<(ulong Player, int Weight)> weights)
    {
        int[] shares = SplitIndexed(amount, weights.Select(w => (decimal)w.Weight).ToList());
        var result = new Dictionary<ulong, int>();
        for (int i = 0; i < weights.Count; i++)
            if (shares[i] > 0) result[weights[i].Player] = result.GetValueOrDefault(weights[i].Player) + shares[i];
        return result;
    }

    public static int[] SplitIndexed(int amount, IReadOnlyList<decimal> weights)
    {
        var shares = new int[weights.Count];
        decimal total = weights.Sum(w => Math.Max(0m, w));
        if (amount <= 0 || total <= 0m) return shares;
        var exact = weights.Select(w => Math.Max(0m, w) * amount / total).ToArray();
        for (int i = 0; i < shares.Length; i++) shares[i] = (int)Math.Floor(exact[i]);
        int left = amount - shares.Sum();
        foreach (int i in Enumerable.Range(0, shares.Length)
                     .Where(i => weights[i] > 0m)
                     .OrderByDescending(i => exact[i] - Math.Floor(exact[i]))
                     .ThenBy(i => i)
                     .Take(left))
            shares[i] += 1;
        return shares;
    }
}
