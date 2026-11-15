// The game's rules this plays by, read from the decompiled game (v0.113):
//  - Each hit of a multi-hit attack is worked out and applied on its own; a target at 0 HP is skipped
//    (CreatureCmd.Damage).
//  - Damage: base, plus additive modifiers (Strength), times every multiplier, floored at zero. It stays
//    a decimal, 11.25 and not 11 (Hook.ModifyDamage).
//  - Block: blocked = min(block, damage); block goes down by (int)blocked, so 11.25 into 12 block leaves 1
//    (Creature.DamageBlockInternal).
//  - HP: what is left (damage - blocked) is rounded down and taken off HP, never below 0, so 11.25 into
//    10 block costs 1 HP (Creature.LoseHpInternal).
// This file is the answer key: it must not use the mod's crediting code.

namespace WhoCarried.Tests.Referee;

[Flags]
public enum Without { Nothing = 0, Weak = 1, StrengthLoss = 2, Protection = 4, All = 7 }

/// <summary>One hit as it was about to land: the facts the game would give the mod.</summary>
public sealed record SimHit(int Victim, int Enemy, int Block, int Hp, decimal Amount,
    int Base, int Strength, int StrengthRemoved, decimal Weak, decimal Vulnerable, decimal Protection);

/// <summary>A block gain between rounds, in order with the hits.</summary>
public sealed record SimBlockGain(int Player);

public static class Simulator
{
    private const decimal WeakMultiplier = 0.75m;
    private const decimal VulnerableMultiplier = 1.5m;

    /// <summary>HP each player lost. <paramref name="seen"/> gets every hit (SimHit) and block gain (SimBlockGain) in order.</summary>
    public static int[] Play(Scenario scenario, Without without = Without.Nothing, Action<object>? seen = null)
    {
        int count = scenario.Players.Count;
        var block = new int[count];
        var hp = new int[count];
        var lost = new int[count];
        for (int i = 0; i < count; i++)
        {
            block[i] = scenario.Players[i].Block;
            hp[i] = scenario.Players[i].Hp;
        }

        foreach (SimRound round in scenario.Rounds)
        {
            foreach (SimAttack attack in round.Attacks)
            {
                SimEnemy enemy = scenario.Enemies[attack.Enemy];
                SimPlayer victim = scenario.Players[attack.Victim];
                int v = attack.Victim;
                int removed = without.HasFlag(Without.StrengthLoss) ? 0 : enemy.StrengthRemoved;
                decimal weak = enemy.Weak && !without.HasFlag(Without.Weak) ? WeakMultiplier : 1m;
                decimal vulnerable = victim.Vulnerable ? VulnerableMultiplier : 1m;
                decimal protect = without.HasFlag(Without.Protection) ? 1m : victim.Protection;

                for (int h = 0; h < attack.Hits; h++)
                {
                    if (hp[v] <= 0) continue;
                    decimal amount = Math.Max(0m, (attack.Base + enemy.Strength - removed) * weak * vulnerable * protect);
                    seen?.Invoke(new SimHit(v, attack.Enemy, block[v], hp[v], amount,
                        attack.Base, enemy.Strength, removed, weak, vulnerable, protect));

                    decimal blocked = Math.Min(block[v], amount);
                    block[v] -= (int)blocked;
                    int taken = Math.Min(hp[v], (int)Math.Floor(amount - blocked));
                    hp[v] -= taken;
                    lost[v] += taken;
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (!scenario.Players[i].KeepsBlock) block[i] = 0;
                int gained = i < round.BlockGained.Count ? round.BlockGained[i] : 0;
                block[i] += gained;
                if (gained > 0) seen?.Invoke(new SimBlockGain(i));
            }
        }
        return lost;
    }
}
