namespace WhoCarried.Core;

public static class EffectCredit
{
    private static readonly IReadOnlyDictionary<ulong, int> Nobody = new Dictionary<ulong, int>();

    public sealed record Kill(bool EffectActing, bool IsEnemy, bool IsAlive, int Hp, bool CountedAsDoom, ulong? EffectOwner,
                              bool HpInfinite = false);

    public static IReadOnlyDictionary<ulong, int>? ForKill(Kill kill, Func<int, IReadOnlyDictionary<ulong, int>>? ownCopy)
    {
        if (!kill.EffectActing || !kill.IsEnemy || !kill.IsAlive || kill.Hp <= 0 || kill.CountedAsDoom || kill.HpInfinite) return null;
        if (ownCopy != null) return ownCopy(kill.Hp);
        return kill.EffectOwner is ulong owner ? new Dictionary<ulong, int> { [owner] = kill.Hp } : Nobody;
    }

    public sealed record NewStacks(bool PlayerApplier, bool FromCard, bool AnotherCreatureApplied, bool OtherDebuffActing);

    public static IReadOnlyDictionary<ulong, int>? ForHandedOn(NewStacks stacks, int amount, Func<int, IReadOnlyDictionary<ulong, int>> owners)
    {
        if (stacks.PlayerApplier || stacks.FromCard || stacks.AnotherCreatureApplied || !stacks.OtherDebuffActing) return null;
        IReadOnlyDictionary<ulong, int> parts = owners(amount);
        return parts.Count > 0 ? parts : null;
    }
}
