using WhoCarried.Core;

namespace WhoCarried.Tests.Referee;

public enum Kind { Weak, StrengthLoss, Protection }

/// <summary>One player's credit for one kind that isn't the truth.</summary>
public sealed record Mismatch(Kind Kind, int Player, int Mod, int Truth)
{
    public bool TooMuch => Mod > Truth;
}

/// <summary>All three credits together against the fight with all three removed.</summary>
public sealed record Joint(int Player, int Mod, int Truth);

/// <summary>
/// Hands each simulated hit to <see cref="KeptOff{TKey}"/> the way <c>Tracker</c> hands it a real one, and compares
/// the credit with the fight played again with that kind left out. Keep each call in step with its Tracker method.
/// </summary>
public static class Feed
{
    private static readonly Kind[] Kinds = { Kind.Weak, Kind.StrengthLoss, Kind.Protection };

    /// <summary>What the mod credits: [kind][player], from the fight as it happened.</summary>
    public static int[][] Credit(Scenario scenario)
    {
        int players = scenario.Players.Count;
        var credit = new int[Kinds.Length][];
        for (int k = 0; k < credit.Length; k++) credit[k] = new int[players];
        var kept = new KeptOff<int>();

        Simulator.Play(scenario, Without.Nothing, seen =>
        {
            if (seen is SimBlockGain gain)
            {
                // Tracker.OnBeforeBlock
                kept.BlockGained(gain.Player);
                return;
            }

            var h = (SimHit)seen;

            // Tracker.OnBeforeDamage
            decimal[] reductions = h.Weak < 1m ? new[] { h.Weak } : Array.Empty<decimal>();
            credit[(int)Kind.Weak][h.Victim] += kept.Weak(h.Victim, h.Block, h.Hp, h.Amount, reductions).Total;

            if (h.StrengthRemoved > 0)
            {
                // Tracker.CreditStrengthLoss
                decimal multiplier = h.Weak * h.Vulnerable * h.Protection;
                decimal? restored = h.Amount <= 0m ? Math.Max(0m, (h.Base + h.Strength) * multiplier) : null;
                credit[(int)Kind.StrengthLoss][h.Victim] +=
                    kept.Strength(h.Victim, h.Block, h.Hp, h.Amount, h.StrengthRemoved, multiplier, restored).Total;
            }

            if (h.Protection < 1m)
            {
                // Tracker.CreditProtection
                var multipliers = new[] { h.Protection };
                decimal? without = Protection.Undo(h.Amount, multipliers)
                    ?? Math.Max(0m, (h.Base + h.Strength - h.StrengthRemoved) * h.Weak * h.Vulnerable);
                credit[(int)Kind.Protection][h.Victim] += kept.Protection(h.Victim, h.Block, h.Hp, h.Amount, multipliers, without).Total;
            }
        });
        return credit;
    }

    /// <summary>The true answer: [kind][player].</summary>
    public static int[][] Truth(Scenario scenario)
    {
        int[] actual = Simulator.Play(scenario);
        var truth = new int[Kinds.Length][];
        foreach (Kind kind in Kinds)
        {
            int[] without = Simulator.Play(scenario, WithoutOf(kind));
            truth[(int)kind] = without.Select((lost, p) => lost - actual[p]).ToArray();
        }
        return truth;
    }

    public static IReadOnlyList<Mismatch> Mismatches(Scenario scenario)
    {
        int[][] credit = Credit(scenario);
        int[][] truth = Truth(scenario);
        var found = new List<Mismatch>();
        foreach (Kind kind in Kinds)
            for (int p = 0; p < scenario.Players.Count; p++)
                if (credit[(int)kind][p] != truth[(int)kind][p])
                    found.Add(new Mismatch(kind, p, credit[(int)kind][p], truth[(int)kind][p]));
        return found;
    }

    /// <summary>Players whose three credits don't add up to the fight with all three removed.</summary>
    public static IReadOnlyList<Joint> JointMismatches(Scenario scenario)
    {
        int[][] credit = Credit(scenario);
        int[] actual = Simulator.Play(scenario);
        int[] bare = Simulator.Play(scenario, Without.All);
        var found = new List<Joint>();
        for (int p = 0; p < scenario.Players.Count; p++)
        {
            int mod = credit.Sum(c => c[p]);
            int truth = bare[p] - actual[p];
            if (mod != truth) found.Add(new Joint(p, mod, truth));
        }
        return found;
    }

    private static Without WithoutOf(Kind kind) => kind switch
    {
        Kind.Weak => Without.Weak,
        Kind.StrengthLoss => Without.StrengthLoss,
        _ => Without.Protection,
    };
}
