namespace WhoCarried.Core;

public sealed class FloorLows
{
    private readonly RunStats _lows = new();
    private readonly Dictionary<ulong, int> _before = new();

    public void Add(ulong player, int hp, int maxHp, int taken)
    {
        bool wentDown = _before.TryGetValue(player, out int before) && taken > 0 && taken >= before;
        _before[player] = hp;
        if (!wentDown) _lows.RecordHp(player, hp, maxHp);
    }

    public (int Hp, int Max) Get(ulong player) =>
        _lows.Get(player) is PlayerTotals t ? (t.LowestHp, t.LowestHpMax) : (0, 0);
}
