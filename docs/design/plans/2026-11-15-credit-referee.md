# A referee for "damage kept off" — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A test that plays random fights twice (as they happened, and with one debuff removed), takes the HP difference as the true "damage kept off", and compares it with what the mod's real crediting code gives.

**Architecture:** The hit-to-hit crediting steps move out of `Game/Tracker.cs` into a pure `Core/KeptOff<TKey>`, with no change to any number or log line. A simulator in `tests/WhoCarried.Tests/Referee/` knows only the game's rules; a small feed hands each simulated hit to `KeptOff` the way `Tracker` does. A seeded generator and a shrinker drive two runs: "must hold" inside the normal test run, and an "open ground" report that never fails.

**Tech Stack:** C# / .NET 9, the repo's console test runner (`[Test]` + `Check`), `System.Random` with fixed seeds. No new dependency.

**Spec:** [A referee for "damage kept off"](../specs/2026-11-15-credit-referee-design.md). Read it first.

## Global constraints

- Work on a new branch `test/credit-referee` cut from `main`. Its first commit adds the spec and this plan (both are uncommitted on `main`). Commit after each task as its steps say. Don't push. It lands on `main` by fast-forward, never a merge commit.
- Build and test with `C:\Program Files\dotnet\dotnet.exe` (the x86 dotnet first on PATH has no SDK). In bash:
  - build: `"/c/Program Files/dotnet/dotnet.exe" build src/WhoCarried -c Release`
  - all tests: `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests`
  - some tests: add `-- <part of the test name>`, e.g. `-- KeptOff`
- `src/WhoCarried/Core` stays free of Godot and game types: the test project compiles it directly.
- **No number and no log line changes.** Task 1 is a move. Task 6 is the only place the mod's behaviour is looked at in a game.
- **Nothing the referee finds gets fixed in this plan.** A mismatch is written down (Task 5). If the "must hold" run fails on something this plan didn't expect, narrow the generator, add a heading for it in the report, and carry on.
- `Referee/Simulator.cs` and `Referee/Scenario.cs` must not mention `DebuffBonus`, `Protection`, `WhatIfBlock` or `KeptOff`. Only `Referee/Feed.cs` may.
- No changelog entry and no strings: nothing a player sees changes.
- **The owner plays on this machine.** Don't deploy or launch the game before Task 6, which has its own rules. Never move, rename or delete a real run file.
- Tests use made-up names only ("A", "B", "Enemy 1").
- Commit messages end with a `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>` paragraph.

## The game's rules the simulator uses

Read from the decompiled v0.113 source (`E:\Claude\sts2-decompiled-v0.113.0`), `CreatureCmd.Damage`, `Creature.DamageBlockInternal`, `Creature.LoseHpInternal`, `Hook.ModifyDamage`:

- Each hit of a multi-hit attack is worked out and applied on its own. A dead target is skipped.
- Damage: base, plus additive modifiers (Strength), times every multiplier, floored at zero. It stays a decimal (11.25).
- Block: `blocked = min(block, damage)`; block goes down by `(int)blocked`. So 11.25 into 12 block leaves 1.
- HP: what is left (`damage - blocked`) is rounded down and taken off HP, never below 0. So 11.25 into 10 block costs 1 HP.

## Review focus

1. **The feed drifting from `Tracker`.** The referee checks `KeptOff` as `Feed.cs` calls it. If `Tracker` calls it differently (another argument order, a different "without" figure), the referee passes and the game is wrong. Each call in `Feed.cs` carries a comment naming the `Tracker` method it mirrors; Task 3's review compares them side by side.
2. **The what-if block in the log line.** `BlockNote(block, whatIf)` must get the what-if block from before the hit, as now. Task 1 tests that `Kept.WhatIfBlock` is the "before" value on a second hit.
3. **A shrunk example that fails for a different reason.** The shrinker must keep the same kind and the same direction (too much or too little), or the printed example explains the wrong bug. Task 4 tests it.
4. **Zeroed hits whose full size is unknown.** `Tracker` credits nothing when the game's "with the Strength back" figure is missing. The simulator always knows it, so this path is not exercised by random fights; Task 1 pins it with a unit test.
5. **Run time.** 5,000 scenarios sit in the normal test run, which has no timeout. Task 4 checks the whole suite still finishes in seconds.

Not covered by the referee, and listed as such in the findings file: pets (their HP, their owner's block), Unblockable hits, damage caps (Intangible), revives, enemies that change target when a player dies.

## Files

| File | Change |
|---|---|
| `src/WhoCarried/Core/KeptOff.cs` | New: the three what-if credits for one enemy hit, and their block ledgers |
| `src/WhoCarried/Game/Fight.cs` | One `KeptOff<Creature>` in place of the three `WhatIfBlock` ledgers and `BlockGained` |
| `src/WhoCarried/Game/Tracker.cs` | `OnBeforeDamage`, `CreditStrengthLoss`, `CreditProtection`, `OnBeforeBlock` call `KeptOff` |
| `tests/WhoCarried.Tests/KeptOffTests.cs` | New |
| `tests/WhoCarried.Tests/Referee/Scenario.cs` | New: the fight as data, and its plain-words description |
| `tests/WhoCarried.Tests/Referee/Simulator.cs` | New: plays a scenario by the game's rules |
| `tests/WhoCarried.Tests/Referee/Feed.cs` | New: hands a played fight to `KeptOff` as `Tracker` would; the two checks |
| `tests/WhoCarried.Tests/Referee/Generator.cs` | New: seeded random scenarios; the shrinker |
| `tests/WhoCarried.Tests/Referee/Report.cs` | New: the open-ground run |
| `tests/WhoCarried.Tests/RefereeTests.cs` | New: simulator, feed, shrinker and "must hold" tests |
| `tests/WhoCarried.Tests/Program.cs` | `referee` as the first argument runs the report |
| `docs/design/referee-findings.md` | New: what the report found |

---

### Task 1: `KeptOff`, and `Tracker` calling it

**Files:**
- Create: `src/WhoCarried/Core/KeptOff.cs`, `tests/WhoCarried.Tests/KeptOffTests.cs`
- Modify: `src/WhoCarried/Game/Fight.cs`, `src/WhoCarried/Game/Tracker.cs` (`OnBeforeDamage`, `CreditProtection`, `CreditStrengthLoss`, `OnBeforeBlock`)

**Interfaces:**
- Consumes: `WhatIfBlock<TKey>`, `DebuffBonus.PreventedShares / Unreduced / StrengthPrevented / StrengthBack`, `Protection.Shares` (all exist).
- Produces:

```csharp
namespace WhoCarried.Core;

/// <summary>HP kept off one hit, per multiplier (one entry for Strength loss), and the what-if block the hit met.</summary>
public readonly record struct Kept(int[] Shares, int WhatIfBlock)
{
    public int Total => Shares.Sum();
}

public sealed class KeptOff<TKey> where TKey : notnull
{
    public KeptOff(IEqualityComparer<TKey>? comparer = null);
    public Kept Weak(TKey blocker, int block, int hp, decimal amount, IReadOnlyList<decimal> reductions);
    public Kept Strength(TKey blocker, int block, int hp, decimal amount, decimal removed, decimal multiplier, decimal? restored);
    public Kept Protection(TKey blocker, int block, int hp, decimal amount, IReadOnlyList<decimal> multipliers, decimal? without);
    public void BlockGained(TKey blocker);
}
```

- [ ] **Step 1: Branch and commit the documents**

```bash
git checkout -b test/credit-referee
git add docs/design/specs/2026-11-15-credit-referee-design.md docs/design/plans/2026-11-15-credit-referee.md
git commit -m "docs: spec and plan for the damage-kept-off referee"
```

- [ ] **Step 2: Write the failing tests** in `KeptOffTests.cs` (keys are strings):

```csharp
[Test]
public static void StrengthLossOnTwoHitsUsesUpTheBlockBetweenThem()
{
    var kept = new KeptOff<string>();
    Kept first = kept.Strength("A", block: 10, hp: 50, amount: 0m, removed: 11m, multiplier: 1m, restored: 7m);
    Kept second = kept.Strength("A", block: 10, hp: 50, amount: 0m, removed: 11m, multiplier: 1m, restored: 7m);
    Check.Equal(0, first.Total, "7 into 10 block");
    Check.Equal(10, first.WhatIfBlock, "the block the first hit met");
    Check.Equal(4, second.Total, "7 into the 3 left");
    Check.Equal(3, second.WhatIfBlock, "the block the second hit met, before it");
}

[Test]
public static void WeakOnTwoHitsUsesUpTheBlockBetweenThem()
{
    // 12 cut to 9, twice, into 14 block: really 9 then 4 past block; unweakened 12 then 10.
    var kept = new KeptOff<string>();
    Check.Equal(0, kept.Weak("A", 14, 50, 9m, new[] { 0.75m }).Total, "both blocked");
    Check.Equal(6, kept.Weak("A", 5, 50, 9m, new[] { 0.75m }).Total, "4 HP really, 10 unweakened");
}

[Test]
public static void ProtectionOnTwoHitsUsesUpTheBlockBetweenThem()
{
    // 20 halved to 10, twice, into 15 block: really 0 then 5; unprotected 5 then 20.
    var kept = new KeptOff<string>();
    Check.Equal(5, kept.Protection("A", 15, 50, 10m, new[] { 0.5m }, without: 20m).Total, "5 vs 0");
    Check.Equal(15, kept.Protection("A", 5, 50, 10m, new[] { 0.5m }, without: 20m).Total, "20 vs 5");
}

[Test]
public static void EachKindKeepsItsOwnBlock()
{
    var kept = new KeptOff<string>();
    kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m);
    Check.Equal(10, kept.Weak("A", 10, 50, 3m, new[] { 0.75m }).WhatIfBlock, "Weak's what-if hasn't used any");
}

[Test]
public static void GainingBlockStartsEveryKindAfresh()
{
    var kept = new KeptOff<string>();
    kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m);
    kept.BlockGained("A");
    Check.Equal(10, kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m).WhatIfBlock, "forgotten");
}

[Test]
public static void AZeroedHitOfUnknownSizeCreditsNothingAndUsesNoBlock()
{
    var kept = new KeptOff<string>();
    Check.Equal(0, kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: null).Total, "no figure, no credit");
    Check.Equal(10, kept.Strength("A", 10, 50, 0m, 11m, 1m, restored: 7m).WhatIfBlock, "nothing was used");
}

[Test]
public static void AHitNothingShrankLeavesTheWeakBlockAlone()
{
    var kept = new KeptOff<string>();
    Kept none = kept.Weak("A", 10, 50, 9m, Array.Empty<decimal>());
    Check.Equal(0, none.Shares.Length, "no multipliers, no shares");
}
```

- [ ] **Step 3: Run them and see them fail**

Run: `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- KeptOff`
Expected: the build fails with `KeptOff<>` and `Kept` not found.

- [ ] **Step 4: Write `Core/KeptOff.cs`**

Three private `WhatIfBlock<TKey>` fields (Weak, Strength, protection), built with the comparer. Each method does exactly what `Tracker` does today, in this order: read `Left(blocker, block)`, work out the shares with the existing pure function passing that as `whatIfBlock`, call `Hit`, return `new Kept(shares, left)`.

- `Weak`: `DebuffBonus.PreventedShares(amount, reductions, block, hp, left)`; `Hit` only when `reductions.Count > 0`, with `DebuffBonus.Unreduced(amount, reductions)`.
- `Strength`: one share, `DebuffBonus.StrengthPrevented(amount, removed, multiplier, restored, block, hp, left)`; `Hit` with `Math.Max(amount, DebuffBonus.StrengthBack(amount, removed, multiplier, restored))`.
- `Protection`: `Protection.Shares(amount, without, multipliers, block, hp, left)`; `Hit` with `Math.Max(amount, without ?? amount)`.
- `BlockGained`: `Forget` on all three.

The class comment says what it is for in the words of `WhatIfBlock`'s own comment, and that `Tracker` supplies the game's figures.

- [ ] **Step 5: Run the tests**

Run: `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- KeptOff`
Expected: 7 PASS.

- [ ] **Step 6: Switch `Fight` and `Tracker` over**

`Fight.cs`: remove `BlockWithoutWeak`, `BlockWithStrength`, `BlockUnprotected` and `BlockGained`; add

```csharp
/// <summary>HP that Weak, Strength loss and teammates' protection kept off enemy hits, and each one's what-if block (<see cref="KeptOff{TKey}"/>).</summary>
public KeptOff<Creature> KeptOff { get; } = new(ReferenceEqualityComparer.Instance);
```

`Tracker.cs`, with the lines around them untouched:
- `OnBeforeDamage`: `Kept weakKept = Fight.Now.KeptOff.Weak(blocker, block, hp, amount, reductions);` replaces the `unweakened` / `kept` / `Hit` lines; the loop reads `weakKept.Shares[i]` and the log line uses `BlockNote(block, weakKept.WhatIfBlock)`.
- `CreditStrengthLoss`: `Kept strong = Fight.Now.KeptOff.Strength(blocker, block, hp, amount, removed, multiplier, restored);` then `ShareStrengthLoss(dealer, strong.Total, ...)` and `BlockNote(block, strong.WhatIfBlock)`.
- `CreditProtection`: `int[] shares = Fight.Now.KeptOff.Protection(blocker, block, hp, amount, multipliers, without).Shares;`
- `OnBeforeBlock`: `Fight.Now.KeptOff.BlockGained(creature);`

- [ ] **Step 7: Build, run everything, and check the move by eye**

Run the build and all tests. Expected: `Build succeeded`, 0 warnings; every test passes (469 before this plan, plus 7).
Then `git diff main -- src/WhoCarried/Game/Tracker.cs`: every changed line is one of the four call sites above, and no log string changed.

- [ ] **Step 8: Commit**

```bash
git add src/WhoCarried/Core/KeptOff.cs src/WhoCarried/Game/Fight.cs src/WhoCarried/Game/Tracker.cs tests/WhoCarried.Tests/KeptOffTests.cs
git commit -m "refactor: damage kept off is worked out in Core/KeptOff, same numbers"
```

---

### Task 2: The scenario and the simulator

**Files:**
- Create: `tests/WhoCarried.Tests/Referee/Scenario.cs`, `tests/WhoCarried.Tests/Referee/Simulator.cs`, `tests/WhoCarried.Tests/RefereeTests.cs`

**Interfaces:**
- Produces (namespace `WhoCarried.Tests.Referee`):

```csharp
/// <param name="Protection">A teammate's buff on this player: 1 = none, 0.5 like Guarded, 0 like Covered.</param>
/// <param name="KeepsBlock">Block isn't cleared between rounds (Barricade-like).</param>
public sealed record SimPlayer(string Name, int Hp, int Block, decimal Protection = 1m, bool Vulnerable = false, bool KeepsBlock = false);

/// <param name="StrengthRemoved">Strength players took off it, in force every round.</param>
/// <param name="Strength">Its own Strength, before that.</param>
public sealed record SimEnemy(string Name, bool Weak = false, int StrengthRemoved = 0, int Strength = 0);

public sealed record SimAttack(int Enemy, int Victim, int Base, int Hits);

/// <param name="BlockGained">Per player, gained after this round's attacks (after block is cleared).</param>
public sealed record SimRound(IReadOnlyList<SimAttack> Attacks, IReadOnlyList<int> BlockGained);

public sealed record Scenario(IReadOnlyList<SimPlayer> Players, IReadOnlyList<SimEnemy> Enemies, IReadOnlyList<SimRound> Rounds)
{
    public string Describe(); // plain words, one line per player, enemy and attack, as in the spec's example
}

[Flags] public enum Without { Nothing = 0, Weak = 1, StrengthLoss = 2, Protection = 4, All = 7 }

/// <summary>One hit as it was about to land: the facts the game would give the mod.</summary>
public sealed record SimHit(int Victim, int Enemy, int Block, int Hp, decimal Amount,
    int Base, int Strength, int StrengthRemoved, decimal Weak, decimal Vulnerable, decimal Protection);

/// <summary>A block gain between rounds, in order with the hits.</summary>
public sealed record SimBlockGain(int Player);

public static class Simulator
{
    /// <summary>HP each player lost. <paramref name="seen"/> gets every hit (SimHit) and block gain (SimBlockGain) in order.</summary>
    public static int[] Play(Scenario scenario, Without without = Without.Nothing, Action<object>? seen = null);
}
```

`SimHit.Weak`, `Vulnerable`, `Protection` are the multipliers in force on that hit (1 when absent or removed by `without`).

- [ ] **Step 1: Write the failing tests** in `RefereeTests.cs`. One helper builds a one-round scenario: `Fight(SimPlayer[] players, SimEnemy[] enemies, params SimAttack[] attacks)` with no block gained.

```csharp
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
```

- [ ] **Step 2: Run them and see them fail**

Run: `... -- Referee`. Expected: the build fails, `Simulator` and the records not found.

- [ ] **Step 3: Write `Scenario.cs` and `Simulator.cs`**

`Play` follows "The game's rules the simulator uses" above, per hit: `damage = max(0, (Base + Strength - StrengthRemoved) * weak * vulnerable * protection)` with Weak 0.75, Vulnerable 1.5, each replaced by 1 (or the Strength removal by 0) when `without` says so. `seen` gets the `SimHit` before block and HP change. After a round's attacks: each player's block is set to 0 unless `KeepsBlock`, then `BlockGained[i]` is added and, when it is above 0, `seen` gets a `SimBlockGain`. `Describe` writes "once", "twice", then "3 times"; a Weak enemy reads "Enemy 1 is Weak."; a protected player "A has a teammate's buff (x0.5)."; Vulnerable "A is Vulnerable."; block gained "After round 1: A gains 3 block."

- [ ] **Step 4: Run the tests, and check the simulator stands alone**

Run: `... -- Referee`. Expected: 7 PASS.
Run: `grep -nE "DebuffBonus|Protection\.|WhatIfBlock|KeptOff" tests/WhoCarried.Tests/Referee/Simulator.cs tests/WhoCarried.Tests/Referee/Scenario.cs`. Expected: no output (the `Protection` field and enum member don't match `Protection\.`; if a line matches, it must not be a call into the mod).

- [ ] **Step 5: Commit**

```bash
git add tests/WhoCarried.Tests/Referee/Scenario.cs tests/WhoCarried.Tests/Referee/Simulator.cs tests/WhoCarried.Tests/RefereeTests.cs
git commit -m "test: a simulator that plays an enemy turn by the game's rules"
```

---

### Task 3: The feed and the two checks

**Files:**
- Create: `tests/WhoCarried.Tests/Referee/Feed.cs`
- Modify: `tests/WhoCarried.Tests/RefereeTests.cs`

**Interfaces:**
- Consumes: Task 1's `KeptOff<TKey>` and `Kept`; Task 2's `Scenario`, `Simulator.Play`, `SimHit`, `SimBlockGain`, `Without`; `Protection.Undo` (exists).
- Produces:

```csharp
public enum Kind { Weak, StrengthLoss, Protection }

/// <summary>One player's credit for one kind that isn't the truth.</summary>
public sealed record Mismatch(Kind Kind, int Player, int Mod, int Truth)
{
    public bool TooMuch => Mod > Truth;
}

/// <summary>All three credits together against the fight with all three removed.</summary>
public sealed record Joint(int Player, int Mod, int Truth);

public static class Feed
{
    /// <summary>What the mod credits: [kind][player], from the fight as it happened.</summary>
    public static int[][] Credit(Scenario scenario);

    /// <summary>The true answer: [kind][player].</summary>
    public static int[][] Truth(Scenario scenario);

    public static IReadOnlyList<Mismatch> Mismatches(Scenario scenario);

    /// <summary>Players whose three credits don't add up to the fight with all three removed.</summary>
    public static IReadOnlyList<Joint> JointMismatches(Scenario scenario);
}
```

- [ ] **Step 1: Write the failing tests** (added to `RefereeTests.cs`):

```csharp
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
```

If `AWhatIfDeathIsAKnownMismatch` turns out wrong about the mod's figure, the test states what the mod really does today and the difference is noted for Task 5; it is there to prove the feed can see a mismatch.

- [ ] **Step 2: Run them and see them fail**

Run: `... -- Referee`. Expected: the build fails, `Feed` not found.

- [ ] **Step 3: Write `Feed.cs`**

`Credit` plays the scenario with `Without.Nothing` and a `KeptOff<int>` keyed by player index. For each `SimHit h`, in `Tracker`'s order, each call under a comment naming the method it mirrors:

- `// Tracker.OnBeforeDamage`: `Weak(h.Victim, h.Block, h.Hp, h.Amount, reductions)` where `reductions` is `[h.Weak]` when `h.Weak < 1`, else empty.
- `// Tracker.CreditStrengthLoss`: only when `h.StrengthRemoved > 0`. `multiplier = h.Weak * h.Vulnerable * h.Protection`. `restored` is given only when `h.Amount <= 0`: the game's figure with the Strength back, `max(0, (h.Base + h.Strength) * multiplier)`.
- `// Tracker.CreditProtection`: only when `h.Protection < 1`. `without = Protection.Undo(h.Amount, [h.Protection])`, and when that is null (x0), the game's figure without the buff: `max(0, (h.Base + h.Strength - h.StrengthRemoved) * h.Weak * h.Vulnerable)`.

For each `SimBlockGain`: `// Tracker.OnBeforeBlock`, `BlockGained(player)`.

`Truth[kind][p] = Play(without that kind)[p] - Play(Nothing)[p]`. `Mismatches` lists every (kind, player) where the two differ. `JointMismatches` compares the three credits summed with `Play(Without.All)[p] - Play(Nothing)[p]`.

- [ ] **Step 4: Run the tests**

Run: `... -- Referee`. Expected: 12 PASS.

- [ ] **Step 5: Compare the feed with `Tracker` side by side**

Open `Feed.cs` beside `Tracker.OnBeforeDamage`, `CreditStrengthLoss` and `CreditProtection`. For each call: same arguments in the same order, the same condition for making it, the same rule for `restored` and `without`. Write any difference into the task's hand-back; don't paper over it in the feed.

- [ ] **Step 6: Commit**

```bash
git add tests/WhoCarried.Tests/Referee/Feed.cs tests/WhoCarried.Tests/RefereeTests.cs
git commit -m "test: compare the mod's kept-off credit with a fight played twice"
```

---

### Task 4: Random fights, the shrinker, and "must hold"

**Files:**
- Create: `tests/WhoCarried.Tests/Referee/Generator.cs`
- Modify: `tests/WhoCarried.Tests/RefereeTests.cs`

**Interfaces:**
- Consumes: Task 2 and 3's types.
- Produces:

```csharp
public static class Generator
{
    /// <summary>The whole space: mixed enemies, block kept between rounds, what-if deaths.</summary>
    public static Scenario Open(int seed);

    /// <summary>Only where the mod is believed right (see the three conditions).</summary>
    public static Scenario MustHold(int seed);

    /// <summary>The conditions <see cref="MustHold"/> guarantees, as a test on any scenario.</summary>
    public static bool IsMustHold(Scenario scenario);

    /// <summary>The smallest scenario still failing <paramref name="fails"/>: greedy, one change at a time.</summary>
    public static Scenario Shrink(Scenario scenario, Func<Scenario, bool> fails);
}
```

Sizes, from the spec: 1 to 3 players, 1 to 3 enemies, 1 to 3 rounds, 1 to 4 attacks a round, base 1 to 30, 1 to 7 hits, HP 1 to 80, block 0 to 40, Strength removed 0 or 1 to 15, own Strength -3 to 6, protection 1, 0.5 or 0. Weighted towards the awkward: half the players get block between 1 and one attack's total; a third get HP within one attack of zero; a third of attacks have a base at or below the Strength removed.

The three "must hold" conditions:
1. **Nobody reaches 0 HP** in any of the five plays (`Nothing`, each kind, `All`). `MustHold` gets there by raising HP, not by retrying.
2. **No block is kept between rounds** (`KeepsBlock` false for everyone).
3. **Enemies are alike in kind:** all Weak or none; all with Strength removed (amounts may differ) or none.

- [ ] **Step 1: Write the failing tests**

```csharp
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
```

- [ ] **Step 2: Run them and see them fail**

Run: `... -- Referee`. Expected: the build fails, `Generator` not found.

- [ ] **Step 3: Write `Generator.cs`**

`new Random(seed)` and nothing else random. `Shrink` tries, in this order and repeating until none helps: drop a round, drop an attack, drop a player (re-pointing attacks; an attack on the dropped player goes too), drop an enemy (likewise), set hits to 1 then one fewer, turn off Weak / Strength removed / own Strength / protection / Vulnerable / KeepsBlock, set a block gain to 0, halve then decrement each number (base, HP, block, Strength removed). A change is kept only when `fails` is still true. A scenario always keeps at least one player, one enemy, one round with one attack.

- [ ] **Step 4: Run the tests**

Run: `... -- Referee`. Expected: 17 PASS. If `KeptOffMatchesTheTruthOnFiveThousandFights` fails, read the printed fight: a real mismatch inside "must hold" is a finding, not a bug in this task. Add its condition to `IsMustHold` / `MustHold` as a fourth condition, name it in the hand-back for Task 5, and run again.

- [ ] **Step 5: Prove the referee catches today's bug**

In `Core/KeptOff.cs`, `Strength`, temporarily pass `block` in place of the what-if block. Run `... -- FiveThousand`.
Expected: FAIL, and the printed fight is one enemy with Strength removed hitting one player more than once into block smaller than the attack's total.
Restore the line (`git checkout src/WhoCarried/Core/KeptOff.cs`) and run again. Expected: PASS. Copy the failing output into the hand-back.

- [ ] **Step 6: Time the whole suite**

Run all tests with `time`. Expected: every test passes and the run takes under 10 seconds beyond the build. If the 5,000 fights take longer, cut the largest sizes, not the count.

- [ ] **Step 7: Commit**

```bash
git add tests/WhoCarried.Tests/Referee/Generator.cs tests/WhoCarried.Tests/RefereeTests.cs
git commit -m "test: 5,000 random fights must match the truth; failures shrink to a small example"
```

---

### Task 5: The open-ground report and the findings

**Files:**
- Create: `tests/WhoCarried.Tests/Referee/Report.cs`, `docs/design/referee-findings.md`
- Modify: `tests/WhoCarried.Tests/Program.cs`

**Interfaces:**
- Consumes: Task 3 and 4's types.
- Produces: `public static class Report { public static void Run(TextWriter output, int fights = 20000); }` and the command `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- referee`.

- [ ] **Step 1: Write the failing test** (in `RefereeTests.cs`):

```csharp
[Test]
public static void ReportListsMismatchesUnderWhatTriggersThem()
{
    var text = new StringWriter();
    Report.Run(text, fights: 2000);
    string report = text.ToString();
    Check.True(report.Contains("A what-if death"), "the HP cap heading");
    Check.True(report.Contains("All three together"), "the joint heading");
    Check.True(report.Contains("seed "), "a seed for each example");
    Check.True(report.Contains("Not covered:"), "what the referee can't see");
}
```

- [ ] **Step 2: Run it and see it fail**

Run: `... -- ReportLists`. Expected: the build fails, `Report` not found.

- [ ] **Step 3: Write `Report.cs` and the switch in `Program.cs`**

`Program.cs`: when `args[0]` is exactly `referee`, call `Report.Run(Console.Out)` and return 0; otherwise as now.

`Run` goes through `Generator.Open(seed)` for each seed. Every per-kind mismatch goes under the first heading that fits its scenario:

1. `A what-if death` — some player reaches 0 HP in one of the five plays.
2. `Block kept between rounds` — a player with `KeepsBlock`.
3. `A debuff on some attackers only` — enemies differ in Weak, or in having Strength removed.
4. Any fourth condition Task 4 had to add.
5. `Anything else`.

Joint mismatches from scenarios that pass `IsMustHold` go under `All three together`, split into "claimed twice" (`Mod > Truth`) and "went to nobody" (`Mod < Truth`).

Per heading and per kind and direction: how many fights, the largest gap, and the smallest example (shrunk with a predicate that keeps the heading, the kind and the direction), printed as seed, both figures and `Describe()`. The report ends with `Not covered:` and the list from this plan's Review focus section. It opens with the count of fights and how many had any mismatch.

- [ ] **Step 4: Run the test and the report**

Run: `... -- ReportLists`. Expected: PASS.
Run: `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- referee`. Expected: the report, exit code 0.
The spec expects two things in it: the HP cap under `A what-if death`, and Weak with Strength loss under `All three together`. If either is missing, find out whether the generator never reaches it or the leftover isn't what we thought, and say which in the findings.

- [ ] **Step 5: Write `docs/design/referee-findings.md`**

From the report, in plain words, for the owner to choose from. Per finding: a one-line name, whether it credits too much or too little, how often it came up in 20,000 fights and the largest gap, the smallest example as the report printed it, what a player would see in a real run, and what fixing it would involve in one or two lines (no code). Order: most frequent first. Then "Not covered", then the exact command to produce the report again and the commit it was run at. `Anything else` being non-empty goes first, marked as unexplained.

- [ ] **Step 6: Run everything and commit**

Run all tests. Expected: all pass.

```bash
git add tests/WhoCarried.Tests/Referee/Report.cs tests/WhoCarried.Tests/Program.cs tests/WhoCarried.Tests/RefereeTests.cs docs/design/referee-findings.md
git commit -m "test: open-ground referee report; docs: what it found"
```

---

### Task 6: One look in a real game

Checks two things no unit test can: `dd73184` (never seen in a game) and Task 1's move.

**Before anything:** run `tasklist | grep -i SlayTheSpire2`. If the game is running, stop and ask the owner; don't deploy, launch or kill. The owner's profile is modded Profile 3: use the test profile the vault's recipes name, never import over a profile. Read the vault notes `STS2-Console-Commands` and `STS2-Console-Testing-Recipes` first; the console opens with `'` (apostrophe). Play only what the check needs and say why first.

- [ ] **Step 1: Build and deploy**

`"/c/Program Files/dotnet/dotnet.exe" build src/WhoCarried -c Release`, then `powershell -File tools/deploy.ps1` (it refuses while the game runs).

- [ ] **Step 2: Set up the fight**

With the console: the Regent with Dying Star in hand, a fight against an enemy whose next attack hits more than once (Mawler's double hit or the Decimillipede), and block on the player that is above one hit and below the attack's total. Write down the block and the attack's base and hit count before ending the turn.

- [ ] **Step 3: Play Dying Star, end the turn, read the log**

In the newest folder under `%APPDATA%\SlayTheSpire2\WhoCarried\runs\`, `events.log` (read only): the `prevented N via DYING_STAR_POWER` lines for that attack. Expected: the later hit's line ends `block B, L left at full size` with `L` below `B`, and the lines' total equals `max(0, hits x base - block)` capped by the attack. Also `mod.log`: 25/25 patches, no error lines.

- [ ] **Step 4: Check Weak the same way** (one multi-hit attack from a Weak enemy into partial block): the `via WEAK_POWER` lines add up to the HP that would have got through unweakened minus the HP that did.

- [ ] **Step 5: Hand back**

Quit the game from its menu. Report the two fights' numbers beside the expected ones. Update the vault: `Projects/Who-Carried.md` (the referee bullet under Open: built, where the findings are, what the game check showed) and today's `Daily/` note. Tell the owner the branch is ready to fast-forward and that the findings file is theirs to choose from.
