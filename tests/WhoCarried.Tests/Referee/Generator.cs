namespace WhoCarried.Tests.Referee;

/// <summary>Seeded random fights and a shrinker. Only <c>new Random(seed)</c> is random, so a seed means the same fight everywhere.</summary>
public static class Generator
{
    /// <summary>The whole space: mixed enemies, block kept between rounds, block gained mid-turn, what-if deaths.</summary>
    public static Scenario Open(int seed) => Build(seed);

    /// <summary>Where the mod must be right: since the per-turn rule, the whole space (<see cref="Open"/>).</summary>
    public static Scenario MustHold(int seed) => Open(seed);

    /// <summary>The conditions <see cref="MustHold"/> guarantees, as a test on any scenario: none any more.</summary>
    public static bool IsMustHold(Scenario scenario) => true;

    private static Scenario Build(int seed)
    {
        var rng = new Random(seed);
        int playerCount = rng.Next(1, 4);
        int enemyCount = rng.Next(1, 4);
        int roundCount = rng.Next(1, 4);

        bool keepsBlock = rng.Next(4) == 0;
        bool mixed = rng.Next(3) == 0;

        // Enemies: either alike in kind or (sometimes) mixed.
        bool allWeak = rng.Next(2) == 0;
        bool allRemoved = rng.Next(2) == 0;
        var enemies = new SimEnemy[enemyCount];
        for (int e = 0; e < enemyCount; e++)
        {
            bool weak = mixed ? rng.Next(2) == 0 : allWeak;
            bool removes = mixed ? rng.Next(2) == 0 : allRemoved;
            enemies[e] = new SimEnemy($"Enemy {e + 1}", weak, removes ? rng.Next(1, 16) : 0, rng.Next(-3, 7));
        }

        var rounds = new SimRound[roundCount];
        for (int r = 0; r < roundCount; r++)
        {
            var attacks = new SimAttack[rng.Next(1, 5)];
            for (int a = 0; a < attacks.Length; a++)
            {
                int enemy = rng.Next(enemyCount);
                int removed = enemies[enemy].StrengthRemoved;
                int baseDamage = removed > 0 && rng.Next(3) == 0 ? rng.Next(1, removed + 1) : rng.Next(1, 31);
                attacks[a] = new SimAttack(enemy, rng.Next(playerCount), baseDamage, rng.Next(1, 8));
            }
            var gained = new int[playerCount];
            for (int p = 0; p < playerCount; p++)
                if (rng.Next(3) == 0) gained[p] = rng.Next(1, 41);
            SimMidGain[]? midTurn = rng.Next(4) == 0
                ? new[] { new SimMidGain(rng.Next(attacks.Length), rng.Next(playerCount), rng.Next(1, 21)) }
                : null;
            rounds[r] = new SimRound(attacks, gained, midTurn);
        }

        var players = new SimPlayer[playerCount];
        for (int p = 0; p < playerCount; p++)
        {
            int block = rng.Next(2) == 0 ? rng.Next(1, Math.Min(40, OneAttackTotal(rng)) + 1) : rng.Next(0, 41);
            int hp = rng.Next(3) == 0 ? rng.Next(1, 31) : rng.Next(1, 81);
            decimal protection = rng.Next(4) switch { 0 => 0.5m, 1 => rng.Next(2) == 0 ? 0m : 0.5m, _ => 1m };
            if (protection == 0m && rng.Next(2) == 0) protection = 1m;
            players[p] = new SimPlayer($"{(char)('A' + p)}", hp, block, protection, rng.Next(4) == 0, keepsBlock && rng.Next(2) == 0);
        }

        return new Scenario(players, enemies, rounds);
    }

    private static int OneAttackTotal(Random rng) => rng.Next(1, 31) * rng.Next(1, 8);

    /// <summary>The smallest scenario still failing <paramref name="fails"/>: greedy, one change at a time.</summary>
    public static Scenario Shrink(Scenario scenario, Func<Scenario, bool> fails)
    {
        bool progress = true;
        while (progress)
        {
            progress = false;
            foreach (Scenario candidate in Candidates(scenario))
            {
                if (!fails(candidate)) continue;
                scenario = candidate;
                progress = true;
                break;
            }
        }
        return scenario;
    }

    private static IEnumerable<Scenario> Candidates(Scenario s)
    {
        // Drop a round.
        if (s.Rounds.Count > 1)
            for (int r = 0; r < s.Rounds.Count; r++)
                yield return s with { Rounds = Minus(s.Rounds, r) };

        // Drop an attack.
        for (int r = 0; r < s.Rounds.Count; r++)
            if (s.Rounds[r].Attacks.Count > 1)
                for (int a = 0; a < s.Rounds[r].Attacks.Count; a++)
                {
                    int dropped = a;
                    var kept = Enumerable.Range(0, s.Rounds[r].Attacks.Count).Where(i => i != dropped).ToList();
                    yield return s with { Rounds = Replace(s.Rounds, r, KeepAttacks(s.Rounds[r], kept)) };
                }

        // Drop a mid-turn gain.
        for (int r = 0; r < s.Rounds.Count; r++)
            if (s.Rounds[r].MidTurn is { Count: > 0 } mid)
                for (int g = 0; g < mid.Count; g++)
                {
                    List<SimMidGain> rest = Minus(mid, g);
                    yield return s with { Rounds = Replace(s.Rounds, r, s.Rounds[r] with { MidTurn = rest.Count > 0 ? rest : null }) };
                }

        // Drop a player, and the attacks on them.
        if (s.Players.Count > 1)
            for (int p = 0; p < s.Players.Count; p++)
            {
                Scenario? dropped = DropPlayer(s, p);
                if (dropped != null) yield return dropped;
            }

        // Drop an enemy, and its attacks.
        if (s.Enemies.Count > 1)
            for (int e = 0; e < s.Enemies.Count; e++)
            {
                Scenario? dropped = DropEnemy(s, e);
                if (dropped != null) yield return dropped;
            }

        // Hits: to 1, then one fewer.
        foreach (Scenario c in EachAttack(s, a => a.Hits > 1 ? new[] { a with { Hits = 1 } } : Array.Empty<SimAttack>())) yield return c;
        foreach (Scenario c in EachAttack(s, a => a.Hits > 2 ? new[] { a with { Hits = a.Hits - 1 } } : Array.Empty<SimAttack>())) yield return c;

        // Turn things off.
        for (int e = 0; e < s.Enemies.Count; e++)
        {
            SimEnemy enemy = s.Enemies[e];
            if (enemy.Weak) yield return s with { Enemies = Replace(s.Enemies, e, enemy with { Weak = false }) };
            if (enemy.StrengthRemoved != 0) yield return s with { Enemies = Replace(s.Enemies, e, enemy with { StrengthRemoved = 0 }) };
            if (enemy.Strength != 0) yield return s with { Enemies = Replace(s.Enemies, e, enemy with { Strength = 0 }) };
        }
        for (int p = 0; p < s.Players.Count; p++)
        {
            SimPlayer player = s.Players[p];
            if (player.Protection != 1m) yield return s with { Players = Replace(s.Players, p, player with { Protection = 1m }) };
            if (player.Vulnerable) yield return s with { Players = Replace(s.Players, p, player with { Vulnerable = false }) };
            if (player.KeepsBlock) yield return s with { Players = Replace(s.Players, p, player with { KeepsBlock = false }) };
        }

        // Block gains to 0.
        for (int r = 0; r < s.Rounds.Count; r++)
            for (int p = 0; p < s.Rounds[r].BlockGained.Count; p++)
                if (s.Rounds[r].BlockGained[p] != 0)
                {
                    int[] gained = s.Rounds[r].BlockGained.ToArray();
                    gained[p] = 0;
                    yield return s with { Rounds = Replace(s.Rounds, r, s.Rounds[r] with { BlockGained = gained }) };
                }

        // Numbers: halve, then take one off.
        foreach (Func<int, int> step in new Func<int, int>[] { n => n / 2, n => n - 1 })
        {
            foreach (Scenario c in EachAttack(s, a => a.Base > 1 && step(a.Base) >= 1 ? new[] { a with { Base = step(a.Base) } } : Array.Empty<SimAttack>())) yield return c;
            for (int p = 0; p < s.Players.Count; p++)
            {
                SimPlayer player = s.Players[p];
                if (player.Hp > 1 && step(player.Hp) >= 1) yield return s with { Players = Replace(s.Players, p, player with { Hp = step(player.Hp) }) };
                if (player.Block > 0 && step(player.Block) >= 0) yield return s with { Players = Replace(s.Players, p, player with { Block = step(player.Block) }) };
            }
            for (int e = 0; e < s.Enemies.Count; e++)
            {
                SimEnemy enemy = s.Enemies[e];
                if (enemy.StrengthRemoved > 1 && step(enemy.StrengthRemoved) >= 1) yield return s with { Enemies = Replace(s.Enemies, e, enemy with { StrengthRemoved = step(enemy.StrengthRemoved) }) };
            }
            for (int r = 0; r < s.Rounds.Count; r++)
                if (s.Rounds[r].MidTurn is { Count: > 0 } mid)
                    for (int g = 0; g < mid.Count; g++)
                        if (mid[g].Amount > 1 && step(mid[g].Amount) >= 1)
                            yield return s with { Rounds = Replace(s.Rounds, r, s.Rounds[r] with { MidTurn = Replace(mid, g, mid[g] with { Amount = step(mid[g].Amount) }) }) };
        }
    }

    /// <summary>The round with only the attacks at <paramref name="kept"/> (old indexes, in order); a mid-turn gain after a dropped attack goes too.</summary>
    private static SimRound KeepAttacks(SimRound round, IReadOnlyList<int> kept)
    {
        var attacks = kept.Select(i => round.Attacks[i]).ToList();
        var mid = (round.MidTurn ?? Array.Empty<SimMidGain>())
            .Where(g => kept.Contains(g.AfterAttack))
            .Select(g => g with { AfterAttack = kept.ToList().IndexOf(g.AfterAttack) })
            .ToList();
        return round with { Attacks = attacks, MidTurn = mid.Count > 0 ? mid : null };
    }

    private static IEnumerable<Scenario> EachAttack(Scenario s, Func<SimAttack, SimAttack[]> change)
    {
        for (int r = 0; r < s.Rounds.Count; r++)
            for (int a = 0; a < s.Rounds[r].Attacks.Count; a++)
                foreach (SimAttack changed in change(s.Rounds[r].Attacks[a]))
                {
                    SimAttack[] attacks = s.Rounds[r].Attacks.ToArray();
                    attacks[a] = changed;
                    yield return s with { Rounds = Replace(s.Rounds, r, s.Rounds[r] with { Attacks = attacks }) };
                }
    }

    private static Scenario? DropPlayer(Scenario s, int dropped)
    {
        var rounds = new List<SimRound>();
        foreach (SimRound round in s.Rounds)
        {
            var kept = Enumerable.Range(0, round.Attacks.Count).Where(a => round.Attacks[a].Victim != dropped).ToList();
            if (kept.Count == 0) continue;
            SimRound left = KeepAttacks(round, kept);
            var attacks = left.Attacks.Select(a => a with { Victim = a.Victim > dropped ? a.Victim - 1 : a.Victim }).ToList();
            var mid = (left.MidTurn ?? Array.Empty<SimMidGain>()).Where(g => g.Player != dropped)
                .Select(g => g with { Player = g.Player > dropped ? g.Player - 1 : g.Player }).ToList();
            rounds.Add(new SimRound(attacks, Minus(round.BlockGained, dropped), mid.Count > 0 ? mid : null));
        }
        return rounds.Count == 0 ? null : s with { Players = Minus(s.Players, dropped), Rounds = rounds };
    }

    private static Scenario? DropEnemy(Scenario s, int dropped)
    {
        var rounds = new List<SimRound>();
        foreach (SimRound round in s.Rounds)
        {
            var kept = Enumerable.Range(0, round.Attacks.Count).Where(a => round.Attacks[a].Enemy != dropped).ToList();
            if (kept.Count == 0) continue;
            SimRound left = KeepAttacks(round, kept);
            rounds.Add(left with { Attacks = left.Attacks.Select(a => a with { Enemy = a.Enemy > dropped ? a.Enemy - 1 : a.Enemy }).ToList() });
        }
        return rounds.Count == 0 ? null : s with { Enemies = Minus(s.Enemies, dropped), Rounds = rounds };
    }

    private static List<T> Minus<T>(IReadOnlyList<T> list, int index)
    {
        var copy = list.ToList();
        copy.RemoveAt(index);
        return copy;
    }

    private static List<T> Replace<T>(IReadOnlyList<T> list, int index, T item)
    {
        var copy = list.ToList();
        copy[index] = item;
        return copy;
    }
}
