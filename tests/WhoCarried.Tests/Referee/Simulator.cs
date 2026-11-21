namespace WhoCarried.Tests.Referee;

[Flags]
public enum Without { Nothing = 0, Weak = 1, StrengthLoss = 2, Protection = 4, All = 7 }

public sealed record SimHit(int Victim, int Enemy, int Block, int Hp, decimal Amount,
    int Base, int Strength, int StrengthRemoved, decimal Weak, decimal Vulnerable, decimal Protection);

public sealed record SimTurnStart(int Round);

public sealed record SimBlockGain(int Player, int Amount);

public static class Simulator
{
    private const decimal WeakMultiplier = 0.75m;
    private const decimal VulnerableMultiplier = 1.5m;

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
