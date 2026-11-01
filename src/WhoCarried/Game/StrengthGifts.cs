using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using WhoCarried.Core;

namespace WhoCarried.Game;

/// <summary>
/// Strength players gave each other in the fight in progress: lasting Strength in a ledger (kept in <see cref="Fight"/>,
/// since a player's creature outlives the fight but its Strength doesn't), temporary Strength read live from the buffs
/// on the attacker. Mirrors how Strength taken off enemies is tracked. Only reads game state.
/// </summary>
internal static class StrengthGifts
{
    /// <summary>A power's amount changed (see <see cref="Tracker.OnPowerChanged"/>).</summary>
    public static void OnPowerChanged(PowerModel power, decimal amount, Creature? applier)
    {
        Creature? owner = power.Owner;
        if (owner == null || owner.IsEnemy || FactsExtractor.PlayerIdOf(owner) is not ulong recipient) return;
        int change = (int)Math.Round(amount);
        if (change == 0 || Giver(applier, recipient, owner, change) is not ulong giver) return;
        if (power is StrengthPower) Adjust(owner, giver, change);
        // Its Strength arrives as a StrengthPower change too; the buff itself is read live, so take it back out here.
        else if (power is TemporaryStrengthPower && power.Type == PowerType.Buff && change > 0) Adjust(owner, giver, -change);
    }

    /// <summary>
    /// Who gave this change: another player named as applier; or, for a positive change the player gave themselves,
    /// a teammate's buff on them acting at a turn boundary (Ritual from a potion thrown at them). Temporary Strength
    /// wearing off names the player themselves and lowers Strength, so it never reaches a teammate's gift.
    /// </summary>
    private static ulong? Giver(Creature? applier, ulong recipient, Creature owner, int change)
    {
        if (FactsExtractor.PlayerIdOf(applier) is ulong named && named != recipient) return named;
        if (change <= 0) return null;
        return EffectSources.Running is PowerModel acting && acting.Owner == owner &&
               FactsExtractor.PlayerIdOf(acting.Applier) is ulong teammate && teammate != recipient
            ? teammate
            : null;
    }

    private static void Adjust(Creature owner, ulong giver, int delta)
    {
        Dictionary<Creature, Dictionary<ulong, int>> ledger = Fight.Now.StrengthGiven;
        if (!ledger.TryGetValue(owner, out Dictionary<ulong, int>? byGiver)) ledger[owner] = byGiver = new();
        byGiver[giver] = byGiver.GetValueOrDefault(giver) + delta;
    }

    /// <summary>Gifted Strength on this attacker as it counts now: lasting and temporary, scaled to their real Strength.</summary>
    public static IReadOnlyList<(ulong Giver, decimal Strength)> At(Creature attacker)
    {
        if (FactsExtractor.PlayerIdOf(attacker) is not ulong self) return Array.Empty<(ulong, decimal)>();
        var gifts = new Dictionary<ulong, int>();
        if (Fight.Now.StrengthGiven.TryGetValue(attacker, out Dictionary<ulong, int>? lasting))
            foreach ((ulong giver, int n) in lasting) gifts[giver] = gifts.GetValueOrDefault(giver) + n;
        foreach (PowerModel p in attacker.Powers.Where(p => p is TemporaryStrengthPower && p.Type == PowerType.Buff && p.Amount > 0))
            if (FactsExtractor.PlayerIdOf(p.Applier) is ulong giver && giver != self)
                gifts[giver] = gifts.GetValueOrDefault(giver) + p.Amount;
        return StrengthGift.Scale(gifts.Select(kv => (kv.Key, kv.Value)).ToList(), attacker.GetPowerAmount<StrengthPower>());
    }
}

/// <summary>A hit on an enemy carrying Strength teammates gave the attacker: its damage, the gifts, its multiplier.</summary>
internal sealed record GiftedHit(decimal Amount, IReadOnlyList<(ulong Giver, decimal Strength)> Gifts, decimal Multiplier);
