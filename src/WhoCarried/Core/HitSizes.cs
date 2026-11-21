namespace WhoCarried.Core;

public static class HitSizes
{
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
