namespace WhoCarried.Core;

[Flags]
public enum KeptKinds { None = 0, Weak = 1, StrengthLoss = 2, Protection = 4, All = 7 }

public readonly record struct TurnKept(int Weak, int StrengthLoss, int Protection,
    int WeakBlock, int StrengthBlock, int ProtectionBlock, bool Counted)
{
    public int Of(KeptKinds kind) => kind switch
    {
        KeptKinds.Weak => Weak,
        KeptKinds.StrengthLoss => StrengthLoss,
        KeptKinds.Protection => Protection,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "one kind only"),
    };
}

public sealed class TurnKeptOff<TKey> where TKey : notnull
{
    private const int Versions = 8;
    private static readonly KeptKinds[] Kinds = { KeptKinds.Weak, KeptKinds.StrengthLoss, KeptKinds.Protection };

    private readonly Dictionary<TKey, int[]> _blockBehind;
    private readonly Dictionary<TKey, int[]> _hpBehind;
    private readonly Dictionary<TKey, bool[]> _dead;
    private readonly Dictionary<TKey, long[]> _sixths;
    private readonly Dictionary<TKey, int[]> _rounded;

    public TurnKeptOff(IEqualityComparer<TKey>? comparer = null)
    {
        _blockBehind = new Dictionary<TKey, int[]>(comparer);
        _hpBehind = new Dictionary<TKey, int[]>(comparer);
        _dead = new Dictionary<TKey, bool[]>(comparer);
        _sixths = new Dictionary<TKey, long[]>(comparer);
        _rounded = new Dictionary<TKey, int[]>(comparer);
    }

    public void TurnStarted()
    {
        _blockBehind.Clear();
        _hpBehind.Clear();
        _dead.Clear();
    }

    public TurnKept Hit(TKey blocker, TKey victim, int block, int hp, IReadOnlyList<decimal?> sizes)
    {
        if (sizes.Count != Versions) throw new ArgumentException("one size per version", nameof(sizes));
        decimal real = sizes[0] ?? throw new ArgumentException("the real hit's size", nameof(sizes));
        int[] blockBehind = Get(_blockBehind, blocker, () => new int[Versions]);
        int[] hpBehind = Get(_hpBehind, victim, () => new int[Versions]);
        bool[] dead = Get(_dead, victim, () => new bool[Versions]);

        var blockBefore = new int[Versions];
        var blockAfter = new int[Versions];
        var hpAfter = new int[Versions];
        var loss = new int[Versions];
        bool counted = true;
        for (int m = 0; m < Versions; m++)
        {
            int b = Math.Max(0, block - blockBehind[m]);
            int h = dead[m] ? 0 : Math.Max(0, hp - hpBehind[m]);
            if (sizes[m] == null) counted = false;
            decimal size = sizes[m] ?? real;
            blockBefore[m] = b;
            if (dead[m])
            {
                blockAfter[m] = b;
                hpAfter[m] = 0;
                continue;
            }
            decimal blocked = Math.Min(b, size);
            blockAfter[m] = b - (int)blocked;
            loss[m] = Math.Min(h, (int)(size - blocked));
            hpAfter[m] = h - loss[m];
        }
        for (int m = 1; m < Versions; m++)
        {
            blockBehind[m] = blockAfter[0] - blockAfter[m];
            hpBehind[m] = hpAfter[0] - hpAfter[m];
            if (hpAfter[m] == 0) dead[m] = true;
        }

        var credit = new int[Kinds.Length];
        if (counted)
        {
            long[] sixths = Get(_sixths, victim, () => new long[Kinds.Length]);
            int[] rounded = Get(_rounded, victim, () => new int[Kinds.Length]);
            for (int k = 0; k < Kinds.Length; k++) sixths[k] += EvenShareInSixths(loss, (int)Kinds[k]);
            int[] now = LargestRemainder(sixths);
            for (int k = 0; k < Kinds.Length; k++)
            {
                credit[k] = now[k] - rounded[k];
                rounded[k] = now[k];
            }
        }
        return new TurnKept(credit[0], credit[1], credit[2],
            blockBefore[(int)KeptKinds.Weak], blockBefore[(int)KeptKinds.StrengthLoss],
            blockBefore[(int)KeptKinds.Protection], counted);
    }

    private static long EvenShareInSixths(int[] loss, int k)
    {
        int others = (int)KeptKinds.All & ~k;
        int a = others & -others;
        int b = others & ~a;
        int V(int set) => loss[set] - loss[0];
        return 2L * (V(k) - V(0))
             + (V(k | a) - V(a))
             + (V(k | b) - V(b))
             + 2L * (V(k | a | b) - V(a | b));
    }

    private static int[] LargestRemainder(long[] sixths)
    {
        long sum = sixths.Sum();
        long total = FloorDiv(sum, 6);
        var whole = new int[sixths.Length];
        var remainder = new long[sixths.Length];
        long given = 0;
        for (int k = 0; k < sixths.Length; k++)
        {
            long floor = FloorDiv(sixths[k], 6);
            whole[k] = (int)floor;
            remainder[k] = sixths[k] - floor * 6;
            given += floor;
        }
        int[] order = Enumerable.Range(0, sixths.Length).OrderByDescending(k => remainder[k]).ThenBy(k => k).ToArray();
        for (long left = total - given, i = 0; left > 0; left--, i++) whole[order[i]]++;
        return whole;
    }

    private static long FloorDiv(long n, long d) => n >= 0 ? n / d : -((-n + d - 1) / d);

    private static T Get<T>(Dictionary<TKey, T> map, TKey key, Func<T> make)
    {
        if (!map.TryGetValue(key, out T? value)) map[key] = value = make();
        return value;
    }
}
