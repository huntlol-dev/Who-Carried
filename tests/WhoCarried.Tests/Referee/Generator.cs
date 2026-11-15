namespace WhoCarried.Tests.Referee;

/// <summary>Seeded random fights and a shrinker. Only <c>new Random(seed)</c> is random, so a seed means the same fight everywhere.</summary>
public static class Generator
{
    private static readonly Without[] Plays = { Without.Nothing, Without.Weak, Without.StrengthLoss, Without.Protection, Without.All };

    /// <summary>The whole space: mixed enemies, block kept between rounds, what-if deaths.</summary>
    public static Scenario Open(int seed) => Build(seed, mustHold: false);

    /// <summary>Only where the mod is believed right (see <see cref="IsMustHold"/>).</summary>
    public static Scenario MustHold(int seed) => Build(seed, mustHold: true);

    /// <summary>The conditions <see cref="MustHold"/> guarantees, as a test on any scenario.</summary>
    public static bool IsMustHold(Scenario scenario)
    {
        if (scenario.Players.Any(p => p.KeepsBlock)) return false;
        if (scenario.Enemies.Select(e => e.Weak).Distinct().Count() > 1) return false;
        if (scenario.Enemies.Select(e => e.StrengthRemoved > 0).Distinct().Count() > 1) return false;
        return !AnyoneReachesZero(scenario);
    }

    private static bool AnyoneReachesZero(Scenario scenario)
    {
        foreach (Without play in Plays)
        {
            int[] lost = Simulator.Play(scenario, play);
            for (int p = 0; p < lost.Length; p++)
                if (lost[p] >= scenario.Players[p].Hp) return true;
        }
        return false;
    }

    private static Scenario Build(int seed, bool mustHold)
    {
        var rng = new Random(seed);
        int playerCount = rng.Next(1, 4);
        int enemyCount = rng.Next(1, 4);
        int roundCount = rng.Next(1, 4);

        bool keepsBlock = !mustHold && rng.Next(4) == 0;
        bool mixed = !mustHold && rng.Next(3) == 0;

        // Enemies: either alike in kind or (on open ground, sometimes) mixed.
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
            rounds[r] = new SimRound(attacks, gained);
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

        var scenario = new Scenario(players, enemies, rounds);
        return mustHold ? WithHpToSurvive(scenario) : scenario;
    }

    private static int OneAttackTotal(Random rng) => rng.Next(1, 31) * rng.Next(1, 8);

    /// <summary>Raises HP, not retrying, until nobody reaches 0 in any of the five plays.</summary>
    private static Scenario WithHpToSurvive(Scenario scenario)
    {
        // Play with HP no fight could use up to see what each player would really lose, then give them one more.
        Scenario probe = scenario with { Players = scenario.Players.Select(p => p with { Hp = int.MaxValue }).ToArray() };
        var need = new int[scenario.Players.Count];
        foreach (Without play in Plays)
        {
            int[] lost = Simulator.Play(probe, play);
            for (int p = 0; p < lost.Length; p++) need[p] = Math.Max(need[p], lost[p] + 1);
        }
        return scenario with { Players = scenario.Players.Select((p, i) => p with { Hp = Math.Max(p.Hp, need[i]) }).ToArray() };
    }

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
                    yield return s with { Rounds = Replace(s.Rounds, r, s.Rounds[r] with { Attacks = Minus(s.Rounds[r].Attacks, a) }) };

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
        }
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
            var attacks = round.Attacks.Where(a => a.Victim != dropped)
                .Select(a => a with { Victim = a.Victim > dropped ? a.Victim - 1 : a.Victim }).ToList();
            if (attacks.Count == 0) continue;
            rounds.Add(new SimRound(attacks, Minus(round.BlockGained, dropped)));
        }
        return rounds.Count == 0 ? null : s with { Players = Minus(s.Players, dropped), Rounds = rounds };
    }

    private static Scenario? DropEnemy(Scenario s, int dropped)
    {
        var rounds = new List<SimRound>();
        foreach (SimRound round in s.Rounds)
        {
            var attacks = round.Attacks.Where(a => a.Enemy != dropped)
                .Select(a => a with { Enemy = a.Enemy > dropped ? a.Enemy - 1 : a.Enemy }).ToList();
            if (attacks.Count == 0) continue;
            rounds.Add(round with { Attacks = attacks });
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
