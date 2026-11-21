using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using WhoCarried.Core;

namespace WhoCarried.Game;

internal static class DebuffBonusTracker
{
    public sealed record Amplifier(PowerModel Power, decimal Multiplier, IReadOnlyList<(PowerModel? Power, decimal Weight)>? Parts = null);

    public sealed record PendingHit(decimal Amount, IReadOnlyList<Amplifier> Amplifiers);

    private static readonly ConditionalWeakTable<PowerModel, StackLedger> Stacks = new();
    private static readonly ConditionalWeakTable<PowerModel, SharedPile> Piles = new();

    private static bool IsSharedPile(PowerModel power) => power is PoisonPower or DoomPower;

    public static void BeforeDamage(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        Fight.Now.BoostedHits.Remove(target);
        if (!target.IsEnemy || amount <= 0m) return;
        List<Amplifier>? found = null;
        foreach (PowerModel power in target.Powers.ToList())
        {
            if (power.Type != PowerType.Debuff) continue;
            decimal multiplier;
            try { multiplier = GameCompat.DamageMultiplicative(power, target, amount, props, dealer, cardSource); }
            catch (Exception) { continue; }
            if (multiplier > 1m)
                (found ??= new List<Amplifier>()).Add(new Amplifier(power, multiplier,
                    VanillaAmplifiers.Parts(power, target, amount, props, dealer, cardSource, multiplier)));
        }
        if (found != null) Fight.Now.BoostedHits[target] = new PendingHit(amount, found);
    }

    public static IReadOnlyList<Amplifier> Reducers(Creature dealer, Creature target, decimal amount, ValueProp props,
                                                    CardModel? cardSource) =>
        DamageMultipliers(dealer, target, amount, props, dealer, cardSource, m => m > 0m && m < 1m);

    public static IReadOnlyList<Amplifier> DamageMultipliers(Creature holder, Creature target, decimal amount, ValueProp props,
                                                             Creature? dealer, CardModel? cardSource, Func<decimal, bool> keep)
    {
        var found = new List<Amplifier>();
        foreach (PowerModel power in holder.Powers.ToList())
        {
            if (power.Type != PowerType.Debuff) continue;
            decimal multiplier;
            try { multiplier = GameCompat.DamageMultiplicative(power, target, amount, props, dealer, cardSource); }
            catch (Exception) { continue; }
            if (keep(multiplier)) found.Add(new Amplifier(power, multiplier,
                VanillaAmplifiers.Parts(power, target, amount, props, dealer, cardSource, multiplier)));
        }
        return found;
    }

    public static IReadOnlyList<Amplifier> BlockReducers(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        var found = new List<Amplifier>();
        foreach (PowerModel power in creature.Powers.ToList())
        {
            if (power.Type != PowerType.Debuff) continue;
            decimal multiplier;
            try { multiplier = power.ModifyBlockMultiplicative(creature, amount, props, cardSource, null); }
            catch (Exception) { continue; }
            if (multiplier > 0m && multiplier < 1m) found.Add(new Amplifier(power, multiplier));
        }
        return found;
    }

    public static decimal DamageMultiplier(IRunState run, Creature target, Creature dealer, ValueProp props, CardModel? cardSource)
    {
        try
        {
            return GameCompat.ModifyDamage(run, target.CombatState, target, dealer, 1m, props, cardSource,
                ModifyDamageHookType.Multiplicative, CardPreviewMode.None);
        }
        catch (Exception)
        {
            return 1m;
        }
    }

    internal sealed record Calc(Creature? Dealer, ValueProp Props, decimal Damage, decimal Result);

    public static void OnDamageCalculated(Creature target, Creature? dealer, decimal damage, ValueProp props, decimal result) =>
        Fight.Now.Calcs[target] = new Calc(dealer, props, damage, result);

    public static decimal? TakeBaseDamage(Creature target, Creature? dealer, decimal amount, ValueProp props) =>
        Fight.Now.Calcs.Remove(target, out Calc? calc) && ReferenceEquals(calc.Dealer, dealer) && calc.Props == props && calc.Result == amount
            ? calc.Damage
            : null;

    public static IReadOnlyList<(PowerModel Power, ulong Giver, decimal Multiplier)> Protectors(Creature target, Creature dealer,
        decimal amount, ValueProp props, CardModel? cardSource, ulong victim)
    {
        var found = new List<(PowerModel, ulong, decimal)>();
        foreach (PowerModel power in target.Powers.ToList())
        {
            if (power.Type != PowerType.Buff || FactsExtractor.PlayerIdOf(power.Applier) is not ulong giver || giver == victim) continue;
            decimal multiplier;
            try { multiplier = GameCompat.DamageMultiplicative(power, target, amount, props, dealer, cardSource); }
            catch (Exception) { continue; }
            if (multiplier >= 0m && multiplier < 1m) found.Add((power, giver, multiplier));
        }
        return found;
    }

    public static decimal? DamageWithout(IRunState run, Creature target, Creature dealer, decimal damage, ValueProp props,
        CardModel? cardSource, IReadOnlyCollection<AbstractModel> leaveOut)
    {
        try
        {
            decimal added = GameCompat.ModifyDamage(run, target.CombatState, target, dealer, damage, props, cardSource,
                ModifyDamageHookType.Additive, CardPreviewMode.None);
            decimal now = added;
            foreach (AbstractModel model in run.IterateHookListeners(target.CombatState))
                if (!leaveOut.Contains(model)) now *= GameCompat.DamageMultiplicative(model, target, now, props, dealer, cardSource);
            return Math.Max(0m, GameCompat.ModifyDamage(run, target.CombatState, target, dealer, Math.Max(0m, now), props,
                cardSource, ModifyDamageHookType.Cap, CardPreviewMode.None));
        }
        catch (Exception) { return null; }
    }

    public static IReadOnlyList<(PowerModel Power, int Amount)> TemporaryStrengthLoss(Creature enemy) =>
        enemy.Powers.Where(p => p is TemporaryStrengthPower && p.Type == PowerType.Debuff && p.Amount > 0)
            .Select(p => (p, p.Amount)).ToList();

    private static readonly ConditionalWeakTable<Creature, Dictionary<ulong, int>> StrengthLoss = new();

    /// <summary>
    /// Lasting Strength a player took off an enemy (Malaise). Negative Strength from a player adds to it; a temporary
    /// Strength-down debuff from that player takes its own amount back out, because it lowered Strength the same way
    /// and is counted on its own.
    /// </summary>
    public static void AdjustStrengthLoss(Creature enemy, ulong player, int delta)
    {
        Dictionary<ulong, int> byPlayer = StrengthLoss.GetOrCreateValue(enemy);
        byPlayer[player] = byPlayer.GetValueOrDefault(player) + delta;
    }

    public static IReadOnlyList<(ulong Player, int Amount)> LastingStrengthLoss(Creature enemy) =>
        StrengthLoss.TryGetValue(enemy, out Dictionary<ulong, int>? byPlayer)
            ? byPlayer.Where(kv => kv.Value > 0).Select(kv => (kv.Key, kv.Value)).ToList()
            : Array.Empty<(ulong, int)>();

    private static readonly ConditionalWeakTable<Creature, TieTurnsByKey<(ulong Player, string Debuff)>> StrengthLossTies = new();

    public static int[] ShareStrengthLoss(Creature enemy, int prevented, IReadOnlyList<((ulong Player, string Debuff) Key, decimal Strength)> parts) =>
        StrengthLossTies.GetOrCreateValue(enemy).Split(prevented, parts);

    public static PendingHit? Take(Creature target) => Fight.Now.BoostedHits.Remove(target, out PendingHit? hit) ? hit : null;

    public static void AddStacks(PowerModel power, ulong? player, int stacks)
    {
        if (stacks <= 0) return;
        // The game has already added them: Hook.AfterPowerAmountChanged fires after the amount changes.
        if (IsSharedPile(power)) Piles.GetOrCreateValue(power).Add(player, stacks, power.Amount);
        else Stacks.GetOrCreateValue(power).Add(player, stacks);
    }

    private static readonly ConditionalWeakTable<PowerModel, StackLedger> BuffStacks = new();

    public static void AddBuffStacks(PowerModel power, ulong? player, int stacks) => BuffStacks.GetOrCreateValue(power).Add(player, stacks);

    public static (IReadOnlyList<(ulong Player, int Weight)> Players, int Total)? BuffStacksOn(PowerModel power)
    {
        if (power.Amount <= 0 || !BuffStacks.TryGetValue(power, out StackLedger? ledger)) return null;
        ledger.SyncTo(power.Amount);
        return (ledger.Active(), power.Amount);
    }

    public static IReadOnlyDictionary<ulong, int>? SplitPile(PowerModel power, int damage)
    {
        IReadOnlyDictionary<ulong, int> credits = Piles.GetOrCreateValue(power).Credit(power.Amount, damage);
        return credits.Count > 0 ? credits : null;
    }

    public static IReadOnlyList<(ulong Player, int Weight)> Weights(PowerModel power)
    {
        if (Stacks.TryGetValue(power, out StackLedger? ledger))
        {
            ledger.SyncTo(power.Amount);
            IReadOnlyList<(ulong Player, int Weight)> active = ledger.Active();
            if (active.Count > 0) return active;
        }
        return Fallback(power, ledger);
    }

    public static IReadOnlyDictionary<ulong, int> Share(PowerModel power, int amount)
    {
        if (Stacks.TryGetValue(power, out StackLedger? ledger))
        {
            ledger.SyncTo(power.Amount);
            if (ledger.Active().Count > 0) return ledger.Share(amount);
        }
        return DebuffBonus.Split(amount, Fallback(power, ledger));
    }

    public static void AddStacks(PowerModel power, IReadOnlyDictionary<ulong, int> parts)
    {
        if (IsSharedPile(power))
        {
            Piles.GetOrCreateValue(power).Add(parts.Select(p => ((ulong?)p.Key, p.Value)).ToList(), power.Amount);
            return;
        }
        StackLedger ledger = Stacks.GetOrCreateValue(power);
        foreach ((ulong player, int stacks) in parts) ledger.Add(player, stacks);
    }

    public static IReadOnlyDictionary<ulong, int> PassOn(PowerModel from, int stacks)
    {
        if (!IsSharedPile(from)) return DebuffBonus.Split(stacks, Weights(from));
        IReadOnlyList<(ulong Player, decimal Share)> shares = Piles.GetOrCreateValue(from).Shares();
        int[] parts = DebuffBonus.SplitIndexed(stacks, shares.Select(s => s.Share).ToList());
        var passed = new Dictionary<ulong, int>();
        for (int i = 0; i < shares.Count; i++)
            if (parts[i] > 0) passed[shares[i].Player] = parts[i];
        return passed;
    }

    public static IReadOnlyDictionary<ulong, int> ShareKill(PowerModel power, int hp) =>
        IsSharedPile(power) ? SplitPile(power, hp) ?? DebuffBonus.Split(hp, Fallback(power, null)) : Share(power, hp);

    private static IReadOnlyList<(ulong Player, int Weight)> Fallback(PowerModel power, StackLedger? ledger)
    {
        if (FactsExtractor.PlayerIdOf(power.Applier) is ulong id) return new[] { (id, 1) };
        return ledger?.Lifetime() ?? Array.Empty<(ulong, int)>();
    }
}
