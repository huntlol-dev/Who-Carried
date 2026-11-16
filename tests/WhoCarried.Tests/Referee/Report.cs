using System.Globalization;

namespace WhoCarried.Tests.Referee;

/// <summary>
/// The open-ground run: every fight from <see cref="Generator.Open"/>, each mismatch put under the first heading that
/// fits its fight, with a count, the largest gap and a shrunk example. Prints; never fails. Same output every run.
/// </summary>
public static class Report
{
    private enum Heading { WhatIfDeath, KeptBlock, SomeAttackersOnly, AnythingElse }

    private static readonly (Heading Heading, string Title, string Meaning)[] Headings =
    {
        (Heading.WhatIfDeath, "A what-if death", "a player reaches 0 HP in some turn, as it happened or with any of Weak, Strength loss and the buff removed"),
        (Heading.KeptBlock, "Block kept between rounds", "a player keeps block between rounds"),
        (Heading.SomeAttackersOnly, "A debuff on some attackers only", "enemies differ in being Weak, or in having Strength taken off"),
        (Heading.AnythingElse, "Anything else", "none of the above"),
    };

    private static readonly Kind[] Kinds = { Kind.Weak, Kind.StrengthLoss, Kind.Protection };

    private static readonly Without[] Plays = Enumerable.Range(0, 8).Select(w => (Without)w).ToArray();

    /// <summary>How many of the smallest fights in a group are shrunk; the smallest result is printed.</summary>
    private const int ShrinkCandidates = 3;

    private static readonly string[] NotCovered =
    {
        "pets (their HP, their owner's block)",
        "Unblockable hits",
        "damage caps (Intangible) and other caps in the game's damage sum",
        "revives",
        "enemies that change target when a player dies",
        "more than one debuff, buff or Strength-loss source on one hit, and how a kind's HP is split between the players who applied it",
        "attacks Strength doesn't apply to (unpowered attacks)",
        "hits whose starting damage the mod never saw (it logs \"protection not counted\" and credits nothing)",
        "buffs a player put on themself (the mod credits only teammates' buffs)",
        "bonus damage on players' own hits (Vulnerable, Strength given) and extra HP a Vulnerable player lost: other stats, outside this referee",
    };

    private sealed record Found(int Seed, Scenario Fight, decimal Gap);

    public static void Run(TextWriter output, int fights = 20000)
    {
        // Scenario.Describe formats the buff's multiplier with the current culture; pin it so every machine prints the same.
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Write(output, fights);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static void Write(TextWriter output, int fights)
    {
        // Per heading, kind and direction (too much first); joint per direction and the kinds in the fight.
        var perKind = new Dictionary<(Heading, Kind, bool), List<Found>>();
        var joint = new Dictionary<(bool, string), List<Found>>();
        var fightsUnder = new Dictionary<Heading, int>();
        // Distinct fights per heading and direction, and per direction what the fights contain.
        var directionUnder = new Dictionary<(Heading, bool), int>();
        var contents = new Dictionary<bool, int[]> { [true] = new int[6], [false] = new int[6] };
        var jointDirection = new Dictionary<bool, int>();
        int withMismatch = 0, mustHold = 0, jointFights = 0;

        for (int seed = 0; seed < fights; seed++)
        {
            Scenario fight = Generator.Open(seed);
            IReadOnlyList<Mismatch> found = Feed.Mismatches(fight);
            if (found.Count > 0)
            {
                withMismatch++;
                Heading heading = HeadingOf(fight);
                fightsUnder[heading] = fightsUnder.GetValueOrDefault(heading) + 1;
                foreach (var group in found.GroupBy(m => (m.Kind, m.TooMuch)))
                    Add(perKind, (heading, group.Key.Kind, group.Key.TooMuch), new Found(seed, fight, group.Max(m => Math.Abs(m.Mod - m.Truth))));

                bool death = AnyoneReachesZero(fight), kept = KeepsBlock(fight), mixed = EnemiesDiffer(fight);
                foreach (bool tooMuch in found.Select(m => m.TooMuch).Distinct())
                {
                    directionUnder[(heading, tooMuch)] = directionUnder.GetValueOrDefault((heading, tooMuch)) + 1;
                    int[] c = contents[tooMuch];
                    c[0]++;
                    if (death) c[1]++;
                    if (kept) c[2]++;
                    if (mixed) c[3]++;
                    if (!kept && !mixed) c[4]++;
                    if (!death && !kept && !mixed) c[5]++;
                }
            }

            if (!Generator.IsMustHold(fight)) continue;
            mustHold++;
            IReadOnlyList<Joint> joints = Feed.JointMismatches(fight);
            if (joints.Count == 0) continue;
            jointFights++;
            string kinds = KindsIn(fight);
            foreach (var group in joints.GroupBy(j => j.Mod > j.Truth))
            {
                jointDirection[group.Key] = jointDirection.GetValueOrDefault(group.Key) + 1;
                Add(joint, (group.Key, kinds), new Found(seed, fight, group.Max(j => (decimal)Math.Abs(j.Mod - j.Truth))));
            }
        }

        output.WriteLine(Inv($"Open ground: {fights} fights (seeds 0 to {fights - 1})."));
        output.WriteLine(Inv($"{withMismatch} had a player whose credit for one kind differs from the truth."));
        output.WriteLine(Inv($"{jointFights} of the {mustHold} fights inside \"must hold\" had a player whose three credits together differ from each turn with all three removed."));
        output.WriteLine("Turn windows: a what-if reaches one turn.");
        output.WriteLine();

        output.WriteLine("What the fights with a mismatch for one kind contain (a fight can be in more than one line):");
        foreach (bool tooMuch in new[] { true, false })
        {
            int[] c = contents[tooMuch];
            output.WriteLine(Inv($"  Credited someone {Direction(tooMuch)}: {Fights(c[0])}."));
            output.WriteLine(Inv($"    with a what-if death: {c[1]}"));
            output.WriteLine(Inv($"    with block kept between rounds: {c[2]}"));
            output.WriteLine(Inv($"    with enemies that differ in Weak or Strength loss: {c[3]}"));
            output.WriteLine(Inv($"    with neither block kept between rounds nor enemies that differ: {c[4]}"));
            output.WriteLine(Inv($"    with none of these three: {c[5]}"));
        }
        output.WriteLine();

        foreach ((Heading heading, string title, string meaning) in Headings)
        {
            output.WriteLine(Inv($"{title}: {Fights(fightsUnder.GetValueOrDefault(heading))} ({meaning})."));
            output.WriteLine(Inv($"  Of these, {Fights(directionUnder.GetValueOrDefault((heading, true)))} credited someone too much and {Fights(directionUnder.GetValueOrDefault((heading, false)))} credited someone too little."));
            bool any = false;
            foreach (Kind kind in Kinds)
                foreach (bool tooMuch in new[] { true, false })
                {
                    if (!perKind.TryGetValue((heading, kind, tooMuch), out List<Found>? list)) continue;
                    any = true;
                    Func<Scenario, Mismatch?> pick = s => HeadingOf(s) == heading
                        ? Feed.Mismatches(s).FirstOrDefault(m => m.Kind == kind && m.TooMuch == tooMuch)
                        : null;
                    WriteGroup(output, $"{KindName(kind)}, {Direction(tooMuch)}", list, s =>
                    {
                        Mismatch? m = pick(s);
                        return m == null ? null : Inv($"player {s.Players[m.Player].Name}: mod {m.Mod}, truth {Number(m.Truth)}");
                    });
                }
            if (!any) output.WriteLine("  (none)");
            output.WriteLine();
        }

        output.WriteLine(Inv($"All three together: {Fights(jointFights)} (inside \"must hold\"; the three credits added up, against each turn with all three removed)."));
        foreach (bool tooMuch in new[] { true, false })
        {
            string label = tooMuch ? "claimed twice (mod more than the truth)" : "went to nobody (mod less than the truth)";
            output.WriteLine(Inv($"  {char.ToUpperInvariant(label[0])}{label[1..]}: {Fights(jointDirection.GetValueOrDefault(tooMuch))}."));
            foreach (var entry in joint.Where(e => e.Key.Item1 == tooMuch).OrderBy(e => e.Key.Item2, StringComparer.Ordinal))
            {
                string kinds = entry.Key.Item2;
                WriteGroup(output, $"{label}, fights with {kinds}", entry.Value, s =>
                {
                    if (!Generator.IsMustHold(s) || KindsIn(s) != kinds) return null;
                    Joint? j = Feed.JointMismatches(s).FirstOrDefault(j => j.Mod > j.Truth == tooMuch);
                    return j == null ? null : Inv($"player {s.Players[j.Player].Name}: mod {j.Mod}, truth {j.Truth}");
                });
            }
        }
        output.WriteLine();

        output.WriteLine("Not covered:");
        foreach (string line in NotCovered) output.WriteLine($"  - {line}");
    }

    /// <summary>
    /// One group: fights, largest gap, and the smallest example. <paramref name="show"/> gives the line for a fight
    /// that still has this mismatch, or null; it is also the shrinker's test, so the example keeps the same failure.
    /// </summary>
    private static void WriteGroup(TextWriter output, string label, List<Found> list, Func<Scenario, string?> show)
    {
        Found largest = list.OrderByDescending(f => f.Gap).ThenBy(f => f.Seed).First();
        output.WriteLine(Inv($"  {label}: {Fights(list.Count)}, largest gap {Number(largest.Gap)} (seed {largest.Seed})."));

        (int Seed, Scenario Fight) smallest = list
            .OrderBy(f => Size(f.Fight)).ThenBy(f => f.Seed)
            .Take(ShrinkCandidates)
            .Select(f => (f.Seed, Fight: Generator.Shrink(f.Fight, s => show(s) != null)))
            .OrderBy(x => Size(x.Fight)).ThenBy(x => x.Seed)
            .First();
        output.WriteLine(Inv($"    Smallest example, shrunk from seed {smallest.Seed}: {show(smallest.Fight)}."));
        foreach (string line in smallest.Fight.Describe().Split('\n', StringSplitOptions.RemoveEmptyEntries))
            output.WriteLine($"      {line.TrimEnd('\r')}");
    }

    private static Heading HeadingOf(Scenario s)
    {
        if (AnyoneReachesZero(s)) return Heading.WhatIfDeath;
        if (KeepsBlock(s)) return Heading.KeptBlock;
        if (EnemiesDiffer(s)) return Heading.SomeAttackersOnly;
        return Heading.AnythingElse;
    }

    private static bool KeepsBlock(Scenario s) => s.Players.Any(p => p.KeepsBlock);

    private static bool EnemiesDiffer(Scenario s) =>
        s.Enemies.Select(e => e.Weak).Distinct().Count() > 1 || s.Enemies.Select(e => e.StrengthRemoved > 0).Distinct().Count() > 1;

    /// <summary>A player reaches 0 HP in some turn, as it happened or with any set of the three removed, each turn from its real start.</summary>
    private static bool AnyoneReachesZero(Scenario s)
    {
        int[][] real = Simulator.TurnLosses(s, Without.Nothing);
        foreach (Without play in Plays)
        {
            int[][] lost = Simulator.TurnLosses(s, play);
            for (int p = 0; p < s.Players.Count; p++)
            {
                int hp = s.Players[p].Hp;
                for (int r = 0; r < lost.Length; r++)
                {
                    if (hp > 0 && lost[r][p] >= hp) return true;
                    hp -= real[r][p];
                }
            }
        }
        return false;
    }

    /// <summary>Which of the three kinds the fight has at all, in words.</summary>
    private static string KindsIn(Scenario s)
    {
        var kinds = new List<string>();
        if (s.Enemies.Any(e => e.Weak)) kinds.Add("Weak");
        if (s.Enemies.Any(e => e.StrengthRemoved > 0)) kinds.Add("Strength loss");
        if (s.Players.Any(p => p.Protection != 1m)) kinds.Add("a teammate's buff");
        return kinds.Count switch
        {
            0 => "none of the three",
            1 => kinds[0],
            _ => string.Join(", ", kinds.Take(kinds.Count - 1)) + " and " + kinds[^1],
        };
    }

    /// <summary>Smaller is easier to read: fewer things, then fewer hits, then smaller numbers.</summary>
    private static (int, int, int) Size(Scenario s)
    {
        var attacks = s.Rounds.SelectMany(r => r.Attacks).ToList();
        int things = s.Players.Count + s.Enemies.Count + s.Rounds.Count + attacks.Count;
        int hits = attacks.Sum(a => a.Hits);
        int numbers = attacks.Sum(a => a.Base) + s.Players.Sum(p => p.Hp + p.Block)
                      + s.Enemies.Sum(e => e.StrengthRemoved + Math.Abs(e.Strength)) + s.Rounds.Sum(r => r.BlockGained.Sum())
                      + s.Rounds.Sum(r => r.MidTurn?.Sum(g => g.Amount) ?? 0);
        return (things, hits, numbers);
    }

    private static void Add<TKey>(Dictionary<TKey, List<Found>> groups, TKey key, Found found) where TKey : notnull
    {
        if (!groups.TryGetValue(key, out List<Found>? list)) groups[key] = list = new List<Found>();
        list.Add(found);
    }

    private static string KindName(Kind kind) => kind switch
    {
        Kind.Weak => "Weak",
        Kind.StrengthLoss => "Strength loss",
        _ => "A teammate's buff",
    };

    /// <summary>A truth or gap in sixths, to two places: 23/6 is 3.83.</summary>
    private static string Number(decimal value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static string Fights(int count) => count == 1 ? "1 fight" : Inv($"{count} fights");

    private static string Direction(bool tooMuch) => tooMuch ? "too much" : "too little";

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
