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

/// <summary>A round (an enemy turn) is about to start its attacks.</summary>
public sealed record SimTurnStart(int Round);

/// <summary>A block gain, between rounds or mid-turn, in order with the hits.</summary>
public sealed record SimBlockGain(int Player, int Amount);

public static class Simulator
{
    private const decimal WeakMultiplier = 0.75m;
    private const decimal VulnerableMultiplier = 1.5m;

    /// <summary>
    /// HP each player lost over the fight, every round played with <paramref name="without"/> removed.
    /// <paramref name="seen"/> gets each round's start (SimTurnStart), every hit (SimHit) and block gain
    /// (SimBlockGain) in order.
    /// </summary>
    public static int[] Play(Scenario scenario, Without without = Without.Nothing, Action<object>? seen = null)
    {
        (int[] block, int[] hp) = Start(scenario);
        var lost = new int[scenario.Players.Count];
        for (int r = 0; r < scenario.Rounds.Count; r++)
        {
            seen?.Invoke(new SimTurnStart(r));
            int[] round = PlayRound(scenario, r, without, block, hp, seen);
            for (int p = 0; p < lost.Length; p++) lost[p] += round[p];
            BetweenRounds(scenario, r, block, seen);
        }
        return lost;
    }

    /// <summary>
    /// HP lost in each round [round][player] when that round alone is played with <paramref name="without"/>
    /// removed, from the real block and HP at its start: the rounds before it are played as they happened.
    /// </summary>
    public static int[][] TurnLosses(Scenario scenario, Without without)
    {
        (int[] block, int[] hp) = Start(scenario);
        var losses = new int[scenario.Rounds.Count][];
        for (int r = 0; r < scenario.Rounds.Count; r++)
        {
            losses[r] = PlayRound(scenario, r, without, (int[])block.Clone(), (int[])hp.Clone(), null);
            PlayRound(scenario, r, Without.Nothing, block, hp, null);
            BetweenRounds(scenario, r, block, null);
        }
        return losses;
    }

    private static (int[] Block, int[] Hp) Start(Scenario scenario)
        => (scenario.Players.Select(p => p.Block).ToArray(), scenario.Players.Select(p => p.Hp).ToArray());

    /// <summary>Round <paramref name="r"/>'s attacks and mid-turn gains on <paramref name="block"/> and <paramref name="hp"/>; HP lost per player.</summary>
    private static int[] PlayRound(Scenario scenario, int r, Without without, int[] block, int[] hp, Action<object>? seen)
    {
        SimRound round = scenario.Rounds[r];
        var lost = new int[scenario.Players.Count];
        for (int a = 0; a < round.Attacks.Count; a++)
        {
            SimAttack attack = round.Attacks[a];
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

            foreach (SimMidGain gain in round.MidTurn ?? Array.Empty<SimMidGain>())
            {
                if (gain.AfterAttack != a) continue;
                block[gain.Player] += gain.Amount;
                seen?.Invoke(new SimBlockGain(gain.Player, gain.Amount));
            }
        }
        return lost;
    }

    /// <summary>After round <paramref name="r"/>: block cleared unless kept, then that round's gains.</summary>
    private static void BetweenRounds(Scenario scenario, int r, int[] block, Action<object>? seen)
    {
        SimRound round = scenario.Rounds[r];
        for (int i = 0; i < block.Length; i++)
        {
            if (!scenario.Players[i].KeepsBlock) block[i] = 0;
            int gained = i < round.BlockGained.Count ? round.BlockGained[i] : 0;
            block[i] += gained;
            if (gained > 0) seen?.Invoke(new SimBlockGain(i, gained));
        }
    }
}
