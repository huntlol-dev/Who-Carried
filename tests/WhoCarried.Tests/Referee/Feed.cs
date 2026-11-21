using WhoCarried.Core;

namespace WhoCarried.Tests.Referee;

public enum Kind { Weak, StrengthLoss, Protection }

/// <summary>One player's credit for one kind that is a whole HP or more away from the truth.</summary>
public sealed record Mismatch(Kind Kind, int Player, int Mod, decimal Truth)
{
    public bool TooMuch => Mod > Truth;
}

/// <summary>All three credits together against each turn with all three removed.</summary>
public sealed record Joint(int Player, int Mod, int Truth);

/// <summary>
/// Hands each simulated hit to <see cref="TurnKeptOff{TKey}"/> the way <c>Tracker</c> hands it a real one (the
/// credit side), and compares the credit with each turn played again every way from its real start (the truth
/// side, which must not use the mod's crediting code). Keep each credit-side call in step with its Tracker method.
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
        var kept = new TurnKeptOff<int>();

        Simulator.Play(scenario, Without.Nothing, seen =>
        {
            if (seen is SimTurnStart)
            {
                // Tracker.OnSideTurnStart
                kept.TurnStarted();
                return;
            }
            // Block gains: nothing to tell; the versions are kept as differences from the real block.
            if (seen is not SimHit h) return;

            // Tracker.OnBeforeDamage
            decimal?[] sizes = HitSizes.FromFigures(h.Amount,
                h.Weak < 1m ? new[] { h.Weak } : Array.Empty<decimal>(),
                h.StrengthRemoved,
                h.Weak * h.Vulnerable * h.Protection,
                h.Protection < 1m ? new[] { h.Protection } : Array.Empty<decimal>());
            for (int m = 0; m < sizes.Length; m++)
            {
                if (sizes[m] != null) continue;
                var removed = (KeptKinds)m;
                bool zeroedWithStrength = h.Amount <= 0m && removed.HasFlag(KeptKinds.StrengthLoss) && h.StrengthRemoved > 0;
                bool coveredRemoved = h.Protection == 0m && removed.HasFlag(KeptKinds.Protection);
                if (!zeroedWithStrength && !coveredRemoved)
                    throw new InvalidOperationException($"HitSizes left version {removed} unknown on {h}");
                // Tracker: DebuffBonusTracker.DamageWithout
                sizes[m] = Math.Max(0m,
                    (h.Base + h.Strength - (removed.HasFlag(KeptKinds.StrengthLoss) ? 0 : h.StrengthRemoved))
                    * (removed.HasFlag(KeptKinds.Weak) ? 1m : h.Weak)
                    * h.Vulnerable
                    * (removed.HasFlag(KeptKinds.Protection) ? 1m : h.Protection));
            }

            // Tracker.OnBeforeDamage
            TurnKept turn = kept.Hit(h.Victim, h.Victim, h.Block, h.Hp, sizes);
            credit[(int)Kind.Weak][h.Victim] += turn.Weak;
            credit[(int)Kind.StrengthLoss][h.Victim] += turn.StrengthLoss;
            credit[(int)Kind.Protection][h.Victim] += turn.Protection;
        });
        return credit;
    }

    /// <summary>
    /// The true answer: [kind][player]. Per round, each kind's extra HP lost when it is removed, averaged over the
    /// six orders of removing the three kinds one by one (the even share), summed over the rounds. Exact: whole
    /// HP summed over the six orders, divided by 6 once at the end.
    /// </summary>
    public static decimal[][] Truth(Scenario scenario)
    {
        int players = scenario.Players.Count;
        var lost = new int[8][][];
        for (int set = 0; set < lost.Length; set++) lost[set] = Simulator.TurnLosses(scenario, (Without)set);

        var sixOrders = new long[Kinds.Length, players];
        foreach (Kind[] order in Orders())
        {
            Without removed = Without.Nothing;
            foreach (Kind kind in order)
            {
                Without next = removed | WithoutOf(kind);
                for (int r = 0; r < scenario.Rounds.Count; r++)
                    for (int p = 0; p < players; p++)
                        sixOrders[(int)kind, p] += lost[(int)next][r][p] - lost[(int)removed][r][p];
                removed = next;
            }
        }

        var truth = new decimal[Kinds.Length][];
        for (int k = 0; k < Kinds.Length; k++)
        {
            truth[k] = new decimal[players];
            for (int p = 0; p < players; p++) truth[k][p] = sixOrders[k, p] / 6m;
        }
        return truth;
    }

    /// <summary>Credits a whole HP or more away from the truth (the mod rounds to whole HP; the truth is in sixths).</summary>
    public static IReadOnlyList<Mismatch> Mismatches(Scenario scenario)
    {
        int[][] credit = Credit(scenario);
        decimal[][] truth = Truth(scenario);
        var found = new List<Mismatch>();
        foreach (Kind kind in Kinds)
            for (int p = 0; p < scenario.Players.Count; p++)
                if (Math.Abs(credit[(int)kind][p] - truth[(int)kind][p]) >= 1m)
                    found.Add(new Mismatch(kind, p, credit[(int)kind][p], truth[(int)kind][p]));
        return found;
    }

    /// <summary>Players whose three credits don't add up to each turn with all three removed, minus what it really cost.</summary>
    public static IReadOnlyList<Joint> JointMismatches(Scenario scenario)
    {
        int[][] credit = Credit(scenario);
        int[][] actual = Simulator.TurnLosses(scenario, Without.Nothing);
        int[][] bare = Simulator.TurnLosses(scenario, Without.All);
        var found = new List<Joint>();
        for (int p = 0; p < scenario.Players.Count; p++)
        {
            int mod = credit.Sum(c => c[p]);
            int truth = 0;
            for (int r = 0; r < scenario.Rounds.Count; r++) truth += bare[r][p] - actual[r][p];
            if (mod != truth) found.Add(new Joint(p, mod, truth));
        }
        return found;
    }

    /// <summary>The six orders of removing the three kinds.</summary>
    private static IEnumerable<Kind[]> Orders()
    {
        foreach (Kind first in Kinds)
            foreach (Kind second in Kinds)
                foreach (Kind third in Kinds)
                    if (first != second && first != third && second != third)
                        yield return new[] { first, second, third };
    }

    private static Without WithoutOf(Kind kind) => kind switch
    {
        Kind.Weak => Without.Weak,
        Kind.StrengthLoss => Without.StrengthLoss,
        _ => Without.Protection,
    };
}
