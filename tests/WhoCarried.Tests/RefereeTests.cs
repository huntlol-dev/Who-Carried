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
    public static void ScenarioDescribesItselfInPlainWords()
    {
        var fight = Fight(new[] { new SimPlayer("A", 50, 10) }, new[] { new SimEnemy("Enemy 1", StrengthRemoved: 11) }, new SimAttack(0, 0, 7, 2));
        string text = fight.Describe();
        Check.True(text.Contains("A has 50 HP, 10 block."), text);
        Check.True(text.Contains("Enemy 1 lost 11 Strength."), text);
        Check.True(text.Contains("Round 1: Enemy 1 hits A for 7, twice."), text);
    }
}
