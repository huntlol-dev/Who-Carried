using WhoCarried.Tests.Referee;

namespace WhoCarried.Tests;

public static class RefereeTests
{
    private static Scenario Fight(SimPlayer[] players, SimEnemy[] enemies, params SimAttack[] attacks)
        => new(players, enemies, new[] { new SimRound(attacks, new int[players.Length]) });

    [Test]
    public static void SimulatorTakesBlockFirstAndRoundsDown()
    {
        // 15 x 0.75 = 11.25 into 10 block: 1 HP.
        var fight = Fight(new[] { new SimPlayer("A", 50, 10) }, new[] { new SimEnemy("Enemy 1", Weak: true) }, new SimAttack(0, 0, 15, 1));
        Check.Equal(1, Simulator.Play(fight)[0], "1.25 past block rounds down");
    }

    [Test]
    public static void SimulatorTakesWholeBlockPointsOnly()
    {
        // 11.25 into 12 block leaves 1; the next 11.25 meets 1 block: 10 HP.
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
    public static void TodaysBugTwoHitsIntoPartialBlockAgrees()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 10) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 11) }, new SimAttack(0, 0, 7, 2));
        Check.Equal(4, Feed.Truth(fight)[(int)Kind.StrengthLoss][0], "truth");
        Check.Equal(4, Feed.Credit(fight)[(int)Kind.StrengthLoss][0], "mod");
        Check.Equal(0, Feed.Mismatches(fight).Count, "no mismatch");
    }

    [Test]
    public static void EachKindIsMeasuredWithTheOthersStillOn()
    {
        var enemy = new SimEnemy("Enemy 1", Weak: true, StrengthRemoved: 5);
        var fight = Fight(new[] { new SimPlayer("A", 100, 0, Protection: 0.5m) }, new[] { enemy }, new SimAttack(0, 0, 21, 1));
        int[][] truth = Feed.Truth(fight);
        Check.Equal(2, truth[(int)Kind.Weak][0], "8 - 6");
        Check.Equal(1, truth[(int)Kind.StrengthLoss][0], "7 - 6");
        Check.Equal(6, truth[(int)Kind.Protection][0], "12 - 6");
        Check.Equal(0, Feed.Mismatches(fight).Count, "the mod agrees on each");
    }

    [Test]
    public static void TheThreeTogetherAreComparedWithTheBareAttack()
    {
        var enemy = new SimEnemy("Enemy 1", Weak: true, StrengthRemoved: 5);
        var fight = Fight(new[] { new SimPlayer("A", 100, 0, Protection: 0.5m) }, new[] { enemy }, new SimAttack(0, 0, 21, 1));
        Joint joint = Feed.JointMismatches(fight).Single();
        Check.Equal(9, joint.Mod, "2 + 1 + 6");
        Check.Equal(15, joint.Truth, "21 - 6: 6 HP went to nobody");
    }

    [Test]
    public static void ACoveredHitIsCreditedFromWhereItStarted()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 0, Protection: 0m) }, new[] { new SimEnemy("Enemy 1") }, new SimAttack(0, 0, 18, 1));
        Check.Equal(18, Feed.Credit(fight)[(int)Kind.Protection][0], "all 18");
        Check.Equal(0, Feed.Mismatches(fight).Count, "agrees");
    }

    [Test]
    public static void AWhatIfDeathIsAKnownMismatch()
    {
        // Three hits of 10 taken to 0 on a 15 HP player: only 15 could be saved; each hit is capped at 15 on its own.
        var fight = Fight(new[] { new SimPlayer("A", 15, 0) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 10) }, new SimAttack(0, 0, 10, 3));
        Mismatch found = Feed.Mismatches(fight).Single();
        Check.Equal(15, found.Truth, "their HP");
        Check.Equal(30, found.Mod, "claimed three times");
        Check.True(found.TooMuch, "too much");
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
        Check.True(open.Any(s => !Generator.IsMustHold(s)), "something outside must-hold");
        Check.True(open.Any(s => s.Players.Any(p => p.KeepsBlock)), "block kept between rounds");
        Check.True(open.Any(s => s.Enemies.Select(e => e.Weak).Distinct().Count() > 1), "mixed Weak");
        Check.True(open.Any(s => s.Rounds.SelectMany(r => r.Attacks).Any(a => a.Hits > 1)), "multi-hit");
    }

    [Test]
    public static void ShrinkerKeepsTheSameFailure()
    {
        // A what-if death buried in a bigger fight.
        var fight = new Scenario(
            new[] { new SimPlayer("A", 15, 0), new SimPlayer("B", 60, 20) },
            new[] { new SimEnemy("Enemy 1", StrengthRemoved: 10), new SimEnemy("Enemy 2", Weak: true) },
            new[]
            {
                new SimRound(new[] { new SimAttack(1, 1, 12, 2), new SimAttack(0, 0, 10, 3) }, new[] { 0, 5 }),
                new SimRound(new[] { new SimAttack(1, 1, 9, 1) }, new[] { 0, 0 }),
            });
        bool Fails(Scenario s) => Feed.Mismatches(s).Any(m => m.Kind == Kind.StrengthLoss && m.TooMuch);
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
            IReadOnlyList<Mismatch> found = Feed.Mismatches(fight);
            if (found.Count == 0) continue;
            Mismatch first = found[0];
            Scenario small = Generator.Shrink(fight, s => Generator.IsMustHold(s) && Feed.Mismatches(s).Any(m => m.Kind == first.Kind && m.TooMuch == first.TooMuch));
            Mismatch shown = Feed.Mismatches(small).First(m => m.Kind == first.Kind && m.TooMuch == first.TooMuch);
            throw new CheckFailed($"seed {seed}: {shown.Kind}, player {small.Players[shown.Player].Name}: mod {shown.Mod}, truth {shown.Truth}\n{small.Describe()}");
        }
    }

    // Measured 2026-11-15 over the same 5,000 must-hold seeds: Weak 2,181, Strength loss 2,280, a teammate's buff 2,600 fights with a non-zero truth; 2,767 fights with a block-breaking multi-hit attack. Floors are 1,000 each.
    // The floors sit well under those counts, so editing the generator can shift them but not empty a kind.
    [Test]
    public static void TheMustHoldFightsStillExerciseEveryKindAndBlockBreakingHits()
    {
        var withTruth = new int[3];
        int blockBreaking = 0;
        for (int seed = 0; seed < 5000; seed++)
        {
            Scenario fight = Generator.MustHold(seed);
            int[][] truth = Feed.Truth(fight);
            for (int kind = 0; kind < withTruth.Length; kind++)
                if (truth[kind].Any(t => t > 0)) withTruth[kind]++;
            // A multi-hit attack into starting block above one hit and below the attack's total.
            if (fight.Rounds[0].Attacks.Any(a => a.Hits >= 2
                && fight.Players[a.Victim].Block > a.Base + fight.Enemies[a.Enemy].Strength
                && fight.Players[a.Victim].Block < (a.Base + fight.Enemies[a.Enemy].Strength) * a.Hits))
                blockBreaking++;
        }
        Check.True(withTruth[(int)Kind.Weak] >= 1000, $"Weak had a non-zero truth in only {withTruth[(int)Kind.Weak]} fights");
        Check.True(withTruth[(int)Kind.StrengthLoss] >= 1000, $"Strength loss had a non-zero truth in only {withTruth[(int)Kind.StrengthLoss]} fights");
        Check.True(withTruth[(int)Kind.Protection] >= 1000, $"A teammate's buff had a non-zero truth in only {withTruth[(int)Kind.Protection]} fights");
        Check.True(blockBreaking >= 1000, $"Only {blockBreaking} fights had a multi-hit attack breaking through block");
    }

    [Test]
    public static void ReportListsMismatchesUnderWhatTriggersThem()
    {
        var text = new StringWriter();
        Report.Run(text, fights: 2000);
        string report = text.ToString();
        Check.True(report.Contains("A what-if death"), "the HP cap heading");
        Check.True(report.Contains("All three together"), "the joint heading");
        Check.True(report.Contains("Smallest example, shrunk from seed "), "a seed for each example");
        Check.True(report.Contains("Not covered:"), "what the referee can't see");
    }
}
