using WhoCarried.Tests.Referee;

namespace WhoCarried.Tests;

public static class RefereeTests
{
    private static Scenario Fight(SimPlayer[] players, SimEnemy[] enemies, params SimAttack[] attacks)
        => new(players, enemies, new[] { new SimRound(attacks, new int[players.Length]) });

    [Test]
    public static void SimulatorTakesBlockFirstAndRoundsDown()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 10) }, new[] { new SimEnemy("Enemy 1", Weak: true) }, new SimAttack(0, 0, 15, 1));
        Check.Equal(1, Simulator.Play(fight)[0], "1.25 past block rounds down");
    }

    [Test]
    public static void SimulatorTakesWholeBlockPointsOnly()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 12) }, new[] { new SimEnemy("Enemy 1", Weak: true) }, new SimAttack(0, 0, 15, 2));
        Check.Equal(10, Simulator.Play(fight)[0], "10.25 past the last block point");
    }

    [Test]
    public static void SimulatorAppliesStrengthBeforeMultipliersAndFloorsAtZero()
    {
        var weak = new SimEnemy("Enemy 1", Weak: true, StrengthRemoved: 11, Strength: 2);
        Check.Equal(4, Simulator.Play(Fight(new[] { new SimPlayer("A", 50, 0) }, new[] { weak }, new SimAttack(0, 0, 15, 1)))[0], "(15 + 2 - 11) x 0.75 = 4.5");
        Check.Equal(0, Simulator.Play(Fight(new[] { new SimPlayer("A", 50, 0) }, new[] { weak }, new SimAttack(0, 0, 7, 3)))[0], "below zero is zero");
    }

    [Test]
    public static void SimulatorStopsAtZeroHp()
    {
        var fight = Fight(new[] { new SimPlayer("A", 10, 0) }, new[] { new SimEnemy("Enemy 1") }, new SimAttack(0, 0, 7, 3));
        int hits = 0;
        Check.Equal(10, Simulator.Play(fight, seen: e => { if (e is SimHit) hits++; })[0], "never more than their HP");
        Check.Equal(2, hits, "the third hit skips a dead target");
    }

    [Test]
    public static void SimulatorLeavesOutWhatItIsAskedTo()
    {
        var enemy = new SimEnemy("Enemy 1", Weak: true, StrengthRemoved: 5);
        var fight = Fight(new[] { new SimPlayer("A", 100, 0, Protection: 0.5m) }, new[] { enemy }, new SimAttack(0, 0, 21, 1));
        Check.Equal(6, Simulator.Play(fight)[0], "(21 - 5) x 0.75 x 0.5 = 6");
        Check.Equal(8, Simulator.Play(fight, Without.Weak)[0], "16 x 0.5");
        Check.Equal(7, Simulator.Play(fight, Without.StrengthLoss)[0], "21 x 0.75 x 0.5 = 7.875");
        Check.Equal(12, Simulator.Play(fight, Without.Protection)[0], "16 x 0.75");
        Check.Equal(21, Simulator.Play(fight, Without.All)[0], "the bare attack");
    }

    [Test]
    public static void SimulatorClearsBlockBetweenRoundsUnlessKept()
    {
        var rounds = new[]
        {
            new SimRound(new[] { new SimAttack(0, 0, 4, 1) }, new[] { 3 }),
            new SimRound(new[] { new SimAttack(0, 0, 10, 1) }, new[] { 0 }),
        };
        var enemies = new[] { new SimEnemy("Enemy 1") };
        Check.Equal(7, Simulator.Play(new Scenario(new[] { new SimPlayer("A", 50, 10) }, enemies, rounds))[0], "6 left is cleared, 3 gained: 10 into 3");
        Check.Equal(1, Simulator.Play(new Scenario(new[] { new SimPlayer("A", 50, 10, KeepsBlock: true) }, enemies, rounds))[0], "6 kept + 3: 10 into 9");
    }

    [Test]
    public static void SimulatorPlaysEachTurnFromItsRealStart()
    {
        var rounds = new[]
        {
            new SimRound(new[] { new SimAttack(0, 0, 10, 2) }, new[] { 0 }),
            new SimRound(new[] { new SimAttack(0, 0, 10, 2) }, new[] { 0 }),
        };
        var fight = new Scenario(new[] { new SimPlayer("A", 15, 0) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 5) }, rounds);
        int[][] real = Simulator.TurnLosses(fight, Without.Nothing);
        int[][] without = Simulator.TurnLosses(fight, Without.StrengthLoss);
        Check.Equal("10,5", string.Join(",", real.Select(r => r[0])), "as it happened");
        Check.Equal("15,5", string.Join(",", without.Select(r => r[0])), "each round from its real start");
    }

    [Test]
    public static void SimulatorAppliesMidTurnBlockToEveryPlay()
    {
        var round = new SimRound(new[] { new SimAttack(0, 0, 10, 1), new SimAttack(0, 0, 10, 1) }, new[] { 0 },
            new[] { new SimMidGain(0, 0, 5) });
        var fight = new Scenario(new[] { new SimPlayer("A", 50, 0) }, new[] { new SimEnemy("Enemy 1", Weak: true) }, new[] { round });
        for (int w = 0; w < 8; w++)
        {
            var without = (Without)w;
            Check.Equal(without.HasFlag(Without.Weak) ? 15 : 9, Simulator.Play(fight, without)[0], $"without {without}");
        }
        var gains = new List<SimBlockGain>();
        Simulator.Play(fight, seen: e => { if (e is SimBlockGain g) gains.Add(g); });
        Check.Equal(new SimBlockGain(0, 5), gains.Single(), "the gain is seen");
        Check.True(fight.Describe().Contains("After Enemy 1's attack: A gains 5 block."), fight.Describe());
    }

    [Test]
    public static void TodaysBugTwoHitsIntoPartialBlockAgrees()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 10) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 11) }, new SimAttack(0, 0, 7, 2));
        Check.Equal(4m, Feed.Truth(fight)[(int)Kind.StrengthLoss][0], "truth");
        Check.Equal(4, Feed.Credit(fight)[(int)Kind.StrengthLoss][0], "mod");
        Check.Equal(0, Feed.Mismatches(fight).Count, "no mismatch");
    }

    [Test]
    public static void EachKindGetsItsEvenShare()
    {
        var enemy = new SimEnemy("Enemy 1", Weak: true, StrengthRemoved: 5);
        var fight = Fight(new[] { new SimPlayer("A", 100, 0, Protection: 0.5m) }, new[] { enemy }, new SimAttack(0, 0, 21, 1));
        decimal[][] truth = Feed.Truth(fight);
        Check.Equal(23m / 6m, truth[(int)Kind.Weak][0], "Weak");
        Check.Equal(17m / 6m, truth[(int)Kind.StrengthLoss][0], "Strength loss");
        Check.Equal(50m / 6m, truth[(int)Kind.Protection][0], "the buff");
    }

    [Test]
    public static void TheThreeTogetherAddUpExactly()
    {
        var enemy = new SimEnemy("Enemy 1", Weak: true, StrengthRemoved: 5);
        var fight = Fight(new[] { new SimPlayer("A", 100, 0, Protection: 0.5m) }, new[] { enemy }, new SimAttack(0, 0, 21, 1));
        decimal[][] truth = Feed.Truth(fight);
        int[][] mod = Feed.Credit(fight);
        Check.Equal(23m / 6m, truth[(int)Kind.Weak][0], "truth Weak");
        Check.Equal(17m / 6m, truth[(int)Kind.StrengthLoss][0], "truth Strength loss");
        Check.Equal(50m / 6m, truth[(int)Kind.Protection][0], "truth buff");
        Check.Equal(4, mod[(int)Kind.Weak][0], "mod Weak");
        Check.Equal(3, mod[(int)Kind.StrengthLoss][0], "mod Strength loss");
        Check.Equal(8, mod[(int)Kind.Protection][0], "mod buff");
        Check.Equal(0, Feed.Mismatches(fight).Count, "each within a whole HP");
        Check.Equal(0, Feed.JointMismatches(fight).Count, "4 + 3 + 8 = 21 - 6");
    }

    [Test]
    public static void ACoveredHitIsCreditedFromWhereItStarted()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 0, Protection: 0m) }, new[] { new SimEnemy("Enemy 1") }, new SimAttack(0, 0, 18, 1));
        Check.Equal(18, Feed.Credit(fight)[(int)Kind.Protection][0], "all 18");
        Check.Equal(0, Feed.Mismatches(fight).Count, "agrees");
    }

    [Test]
    public static void AWhatIfDeathNowAgrees()
    {
        var fight = Fight(new[] { new SimPlayer("A", 15, 0) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 10) }, new SimAttack(0, 0, 10, 3));
        Check.Equal(15, Feed.Credit(fight)[(int)Kind.StrengthLoss][0], "mod: their HP");
        Check.Equal(15m, Feed.Truth(fight)[(int)Kind.StrengthLoss][0], "truth: their HP");
        Check.Equal(0, Feed.Mismatches(fight).Count, "no mismatch");
    }

    [Test]
    public static void ScenarioDescribesItselfInPlainWords()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 10) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 11) }, new SimAttack(0, 0, 7, 2));
        string text = fight.Describe();
        Check.True(text.Contains("A has 50 HP, 10 block."), text);
        Check.True(text.Contains("Enemy 1 lost 11 Strength."), text);
        Check.True(text.Contains("Round 1: Enemy 1 hits A for 7, twice."), text);
    }

    [Test]
    public static void GeneratorIsTheSameEveryTime()
    {
        Check.Equal(Generator.Open(7).Describe(), Generator.Open(7).Describe(), "seed 7");
        Check.True(Generator.Open(7).Describe() != Generator.Open(8).Describe(), "seeds differ");
    }

    [Test]
    public static void MustHoldScenariosKeepTheirConditions()
    {
        for (int seed = 0; seed < 500; seed++)
            Check.True(Generator.IsMustHold(Generator.MustHold(seed)), $"seed {seed}");
    }

    [Test]
    public static void OpenGroundReachesTheAwkwardCases()
    {
        var open = Enumerable.Range(0, 500).Select(Generator.Open).ToList();
        Check.True(open.Any(s => s.Players.Any(p => p.KeepsBlock)), "block kept between rounds");
        Check.True(open.Any(s => s.Enemies.Select(e => e.Weak).Distinct().Count() > 1), "mixed Weak");
        Check.True(open.Any(s => s.Rounds.SelectMany(r => r.Attacks).Any(a => a.Hits > 1)), "multi-hit");
        Check.True(open.Any(s => s.Rounds.Any(r => r.MidTurn is { Count: > 0 })), "block gained mid-turn");
    }

    [Test]
    public static void ShrinkerKeepsTheSameFailure()
    {
        var fight = new Scenario(
            new[] { new SimPlayer("A", 15, 0), new SimPlayer("B", 60, 20) },
            new[] { new SimEnemy("Enemy 1", StrengthRemoved: 10), new SimEnemy("Enemy 2", Weak: true) },
            new[]
            {
                new SimRound(new[] { new SimAttack(1, 1, 12, 2), new SimAttack(0, 0, 10, 3) }, new[] { 0, 5 }),
                new SimRound(new[] { new SimAttack(1, 1, 9, 1) }, new[] { 0, 0 }),
            });
        bool Fails(Scenario s) => s.Rounds.SelectMany(r => r.Attacks).Any(a => a.Hits >= 2 && s.Enemies[a.Enemy].StrengthRemoved > 0);
        Scenario small = Generator.Shrink(fight, Fails);
        Check.True(Fails(small), "still the same failure");
        Check.Equal(1, small.Players.Count, "one player");
        Check.Equal(1, small.Enemies.Count, "one enemy");
        Check.Equal(1, small.Rounds.Count, "one round");
    }

    [Test]
    public static void KeptOffMatchesTheTruthOnFiveThousandFights()
    {
        for (int seed = 0; seed < 5000; seed++)
        {
            Scenario fight = Generator.MustHold(seed);
            IReadOnlyList<Joint> joints = Feed.JointMismatches(fight);
            if (joints.Count > 0)
            {
                Scenario shrunk = Generator.Shrink(fight, s => Generator.IsMustHold(s) && Feed.JointMismatches(s).Count > 0);
                Joint j = Feed.JointMismatches(shrunk).First();
                throw new CheckFailed($"seed {seed}: all three together, player {shrunk.Players[j.Player].Name}: mod {j.Mod}, truth {j.Truth}\n{shrunk.Describe()}");
            }

            IReadOnlyList<Mismatch> found = Feed.Mismatches(fight);
            if (found.Count == 0) continue;
            Mismatch first = found[0];
            Scenario small = Generator.Shrink(fight, s => Generator.IsMustHold(s) && Feed.Mismatches(s).Any(m => m.Kind == first.Kind && m.TooMuch == first.TooMuch));
            Mismatch shown = Feed.Mismatches(small).First(m => m.Kind == first.Kind && m.TooMuch == first.TooMuch);
            throw new CheckFailed($"seed {seed}: {shown.Kind}, player {small.Players[shown.Player].Name}: mod {shown.Mod}, truth {shown.Truth}\n{small.Describe()}");
        }
    }

    [Test]
    public static void TheMustHoldFightsStillExerciseEveryKindAndBlockBreakingHits()
    {
        var withTruth = new int[3];
        int blockBreaking = 0, death = 0, whatIfOnly = 0, noDeath = 0, keepsBlock = 0, mixed = 0, midTurn = 0;
        for (int seed = 0; seed < 5000; seed++)
        {
            Scenario fight = Generator.MustHold(seed);
            (bool really, bool whatIf) = Deaths(fight);
            if (really || whatIf) death++;
            else noDeath++;
            if (whatIf && !really) whatIfOnly++;
            if (fight.Players.Any(p => p.KeepsBlock)) keepsBlock++;
            if (fight.Enemies.Select(e => e.Weak).Distinct().Count() > 1
                || fight.Enemies.Select(e => e.StrengthRemoved > 0).Distinct().Count() > 1) mixed++;
            if (fight.Rounds.Any(r => r.MidTurn is { Count: > 0 })) midTurn++;
            decimal[][] truth = Feed.Truth(fight);
            for (int kind = 0; kind < withTruth.Length; kind++)
                if (truth[kind].Any(t => t > 0)) withTruth[kind]++;
            if (fight.Rounds[0].Attacks.Any(a => a.Hits >= 2
                && fight.Players[a.Victim].Block > a.Base + fight.Enemies[a.Enemy].Strength
                && fight.Players[a.Victim].Block < (a.Base + fight.Enemies[a.Enemy].Strength) * a.Hits))
                blockBreaking++;
        }
        Check.True(withTruth[(int)Kind.Weak] >= 1000, $"Weak had a non-zero truth in only {withTruth[(int)Kind.Weak]} fights");
        Check.True(withTruth[(int)Kind.StrengthLoss] >= 1000, $"Strength loss had a non-zero truth in only {withTruth[(int)Kind.StrengthLoss]} fights");
        Check.True(withTruth[(int)Kind.Protection] >= 1000, $"A teammate's buff had a non-zero truth in only {withTruth[(int)Kind.Protection]} fights");
        Check.True(blockBreaking >= 1000, $"Only {blockBreaking} fights had a multi-hit attack breaking through block");
        Check.True(death >= 2000, $"Only {death} fights had a player reach 0 HP in some version of a turn");
        Check.True(whatIfOnly >= 400, $"Only {whatIfOnly} fights had a player reach 0 HP only in a what-if version");
        Check.True(noDeath >= 150, $"Only {noDeath} fights had no player reach 0 HP in any version");
        Check.True(keepsBlock >= 400, $"Only {keepsBlock} fights had a player keep block between rounds");
        Check.True(mixed >= 400, $"Only {mixed} fights had enemies that differ in Weak or Strength loss");
        Check.True(midTurn >= 1000, $"Only {midTurn} fights had block gained mid-turn");
    }

    private static (bool Really, bool WhatIf) Deaths(Scenario fight)
    {
        int[][] real = Simulator.TurnLosses(fight, Without.Nothing);
        bool really = false, whatIf = false;
        for (int w = 0; w < 8; w++)
        {
            int[][] lost = Simulator.TurnLosses(fight, (Without)w);
            for (int p = 0; p < fight.Players.Count; p++)
            {
                int hp = fight.Players[p].Hp;
                for (int r = 0; r < lost.Length; r++)
                {
                    if (hp > 0 && lost[r][p] >= hp)
                    {
                        if (w == 0) really = true;
                        else whatIf = true;
                    }
                    hp -= real[r][p];
                }
            }
        }
        return (really, whatIf);
    }

    [Test]
    public static void ReportListsMismatchesUnderWhatTriggersThem()
    {
        var text = new StringWriter();
        Report.Run(text, fights: 2000);
        string report = text.ToString();
        Check.True(report.Contains("A what-if death"), "the HP cap heading");
        Check.True(report.Contains("All three together"), "the joint heading");
        Check.True(report.Contains("Turn windows: a what-if reaches one turn."), "the rule it judges by");
        Check.True(report.Contains("Not covered:"), "what the referee can't see");
    }
}
