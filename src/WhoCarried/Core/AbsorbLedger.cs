using System.Runtime.CompilerServices;

namespace WhoCarried.Core;

public sealed class AbsorbLedger
{
    private sealed class Entry
    {
        public decimal Amount;
        public List<string>? Layers;
    }

    private readonly Dictionary<object, Entry> _byTarget = new(ReferenceEqualityComparer.Instance);

    public void Add(object target, decimal amount, string? layer = null)
    {
        if (amount <= 0m) return;
        if (!_byTarget.TryGetValue(target, out Entry? entry)) _byTarget[target] = entry = new Entry();
        entry.Amount += amount;
        if (string.IsNullOrEmpty(layer)) return;
        entry.Layers ??= new List<string>();
        if (!entry.Layers.Contains(layer)) entry.Layers.Add(layer);
    }

    public (int Amount, IReadOnlyList<string> Layers) Take(object target) =>
        _byTarget.Remove(target, out Entry? entry)
            ? ((int)entry.Amount, (IReadOnlyList<string>?)entry.Layers ?? Array.Empty<string>())
            : (0, Array.Empty<string>());

    public void Clear(object target) => _byTarget.Remove(target);

    public void Clear() => _byTarget.Clear();

    public static bool CountsOn(bool enemy, bool gameContentActed) => !(enemy && gameContentActed);
}
