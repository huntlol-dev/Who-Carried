namespace WhoCarried.Core;

public sealed class StackLedger
{
    private readonly List<(ulong? Player, int Stacks)> _queue = new();
    private readonly List<(ulong Player, int Stacks)> _lifetime = new();

    private readonly TieTurns _ties = new();

    public void Add(ulong? player, int stacks)
    {
        if (stacks <= 0) return;
        _queue.Add((player, stacks));
        if (player is not ulong id) return;
        int at = _lifetime.FindIndex(e => e.Player == id);
        if (at < 0) _lifetime.Add((id, stacks));
        else _lifetime[at] = (id, _lifetime[at].Stacks + stacks);
    }

    public void SyncTo(int amount)
    {
        if (amount < 0) return;
        int total = _queue.Sum(e => e.Stacks);
        if (total < amount)
        {
            _queue.Insert(0, (null, amount - total));
            return;
        }
        int wornOff = total - amount;
        while (wornOff > 0 && _queue.Count > 0)
        {
            (ulong? player, int stacks) = _queue[0];
            if (stacks <= wornOff)
            {
                wornOff -= stacks;
                _queue.RemoveAt(0);
            }
            else
            {
                _queue[0] = (player, stacks - wornOff);
                wornOff = 0;
            }
        }
    }

    public IReadOnlyList<(ulong Player, int Weight)> Active()
    {
        var active = new List<(ulong Player, int Weight)>();
        foreach ((ulong? player, int stacks) in _queue)
        {
            if (player is not ulong id) continue;
            int at = active.FindIndex(e => e.Player == id);
            if (at < 0) active.Add((id, stacks));
            else active[at] = (id, active[at].Weight + stacks);
        }
        return active;
    }

    public IReadOnlyDictionary<ulong, int> Share(int amount)
    {
        var active = Active().ToDictionary(e => e.Player, e => e.Weight);
        int[] points = _ties.Split(amount, _lifetime.Select(e => (decimal)active.GetValueOrDefault(e.Player)).ToList());
        var shares = new Dictionary<ulong, int>();
        for (int i = 0; i < _lifetime.Count; i++)
            if (points[i] > 0) shares[_lifetime[i].Player] = points[i];
        return shares;
    }

    public IReadOnlyList<(ulong Player, int Weight)> Lifetime() => _lifetime.ToList();
}
