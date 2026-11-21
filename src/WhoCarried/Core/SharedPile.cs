namespace WhoCarried.Core;

public sealed class SharedPile
{
    private readonly List<(ulong? Player, decimal Share)> _shares = new();

    private readonly TieTurns _ties = new();

    private const decimal Dust = 0.000001m;

    public void Add(ulong? player, int stacks, int pileAfter)
    {
        if (stacks <= 0) return;
        ShrinkTo(pileAfter - stacks);
        int at = _shares.FindIndex(s => s.Player == player);
        if (at < 0) _shares.Add((player, stacks));
        else _shares[at] = (player, _shares[at].Share + stacks);
    }

    public void Add(IReadOnlyList<(ulong? Player, int Stacks)> parts, int pileAfter)
    {
        int size = pileAfter - parts.Sum(p => Math.Max(0, p.Stacks));
        foreach ((ulong? player, int stacks) in parts)
        {
            if (stacks <= 0) continue;
            Add(player, stacks, size += stacks);
        }
    }

    public IReadOnlyDictionary<ulong, int> Credit(int pileNow, int damage)
    {
        ShrinkTo(pileNow);
        var credits = new Dictionary<ulong, int>();
        IReadOnlyList<(ulong Player, decimal Share)> players = Shares();
        if (damage <= 0 || players.Count == 0) return credits;

        int[] points = _ties.Split(damage, players.Select(p => p.Share).ToList());
        for (int i = 0; i < players.Count; i++)
            if (points[i] > 0) credits[players[i].Player] = points[i];
        return credits;
    }

    public IReadOnlyList<(ulong Player, decimal Share)> Shares() =>
        _shares.Where(s => s.Player.HasValue).Select(s => (s.Player.GetValueOrDefault(), s.Share)).ToList();

    private void ShrinkTo(int amount)
    {
        if (amount <= 0)
        {
            _shares.Clear();
            _ties.Reset();
            return;
        }
        decimal total = _shares.Sum(s => s.Share);
        if (total > amount + Dust)
        {
            for (int i = 0; i < _shares.Count; i++)
                _shares[i] = (_shares[i].Player, _shares[i].Share * amount / total);
        }
        else if (total < amount - Dust)
        {
            decimal unseen = amount - total;
            int at = _shares.FindIndex(s => s.Player == null);
            if (at < 0) _shares.Add((null, unseen));
            else _shares[at] = (null, _shares[at].Share + unseen);
        }
    }
}
