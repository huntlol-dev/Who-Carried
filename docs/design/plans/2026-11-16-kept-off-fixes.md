# Fixing "damage kept off" — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Credit Weak, Strength loss and teammates' protection by their even share of what each turn's what-ifs show, so the referee's four findings go away and the referee checks deaths, overlaps, block gains and mixed enemies exactly.

**Architecture:** A new pure `Core/TurnKeptOff<TKey>` keeps, per player, eight versions of the current turn (one per set of kinds removed) as differences from the real block and HP, applies each enemy hit to all of them, and credits each kind its even share (Shapley value, in whole sixths, rounded by largest remainder on running totals). `Core/HitSizes` works a hit's size in each version out from the game's figures where arithmetic can; `Tracker` asks the game for the rest. The referee's truth changes to "each turn played every way from its real start, even shares", written independently in the test project.

**Tech Stack:** C# / .NET 9, Harmony, the repo's console test runner (`[Test]`, `Check`).

**Spec:** [Fixing what the referee found](../specs/2026-11-15-kept-off-fixes-design.md). Read it first. Background: [the referee spec](../specs/2026-11-15-credit-referee-design.md) and `docs/design/referee-findings.md`.

## Global constraints

- Branch `test/credit-referee` (rebased on `main`). Commit after each task; don't push. Lands on `main` by fast-forward.
- Build/test with `C:\Program Files\dotnet\dotnet.exe`. Bash: build `"/c/Program Files/dotnet/dotnet.exe" build src/WhoCarried -c Release` (0 warnings); tests `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests [-- <name part>]`; report `... -- referee`.
- `src/WhoCarried/Core` stays free of Godot and game types.
- `Referee/Simulator.cs`, `Referee/Scenario.cs`, and the truth code must not use `TurnKeptOff`, `HitSizes`, `KeptKinds`, `DebuffBonus` or `Protection` (the mod's). Only `Referee/Feed.cs`'s credit side may.
- The even share is the Shapley value over the three kinds, in sixths: for kind k, `6·φk = 2·[v(k)−v(∅)] + 1·[v(k+a)−v(a)] + 1·[v(k+b)−v(b)] + 2·[v(k+a+b)−v(a+b)]` where a, b are the other two kinds and `v(S)` = HP lost in the version with S removed. The three add up to `6·[v(all)−v(∅)]`.
- Rounding: per victim, per fight, keep each kind's running total in sixths; after each hit, round the three to whole HP by largest remainder so they add up to the running total of `v(all)−v(∅)`; ties go Weak, Strength loss, buff. A kind's credit for the hit = change in its rounded total (can be negative).
- Versions reset to the real block and HP at the start of every turn (`Hook.BeforeSideTurnStart`). A version at 0 HP stays at 0 until the reset.
- An enemy hit's size in a version that can't be worked out: that version takes the real hit's size, and the hit credits nothing (logged as not counted, as today's "protection not counted").
- Every new log line must be read back by `LogReplay` to the same stats.
- No new on-screen strings. Changelog entry under `## [Unreleased]`, "### Fixed" (Task 4). Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- The owner plays on this machine: don't deploy or launch the game in Tasks 1–4. Another session may leave uncommitted files in this checkout: `git add` only your own files by path; never stash, restore or commit theirs.

## Review focus

1. **The feed drifting from `Tracker`** (as in the referee plan): `Feed.cs` must build the eight sizes and call `TurnKeptOff.Hit` exactly as `Tracker` does, including the fallback when arithmetic can't. Task 3's review compares them.
2. **Take-backs replaying.** A "took back" line must subtract in `LogReplay` exactly what `RunStats` subtracted live, or replayed runs drift from saved ones. Task 3 pins it with a round-trip test.
3. **A take-back larger than what a player holds.** Splitting a negative share between appliers can take from a player more than they were given; their entry floors at 0. Task 3 pins it.
4. **Pets.** Block differences keyed on the owner, HP differences on the pet. Task 1 pins a pet hit and an owner hit sharing block.
5. **Truth independence.** The referee's new truth computes the even share by averaging over the six removal orders, not by the weights above, so the same mistake can't be in both. Task 2 pins the 21-damage example both ways.

## Files

| File | Change |
|---|---|
| `src/WhoCarried/Core/TurnKeptOff.cs` | New: versions, even shares, rounding |
| `src/WhoCarried/Core/HitSizes.cs` | New: a hit's size in each version from the game's figures |
| `src/WhoCarried/Core/RunStats.cs` | Take-back methods |
| `src/WhoCarried/Core/LogReplay.cs` | Read take-back lines |
| `src/WhoCarried/Game/Tracker.cs` | Enemy-hit crediting through `TurnKeptOff`; turn start; take-backs |
| `src/WhoCarried/Game/Fight.cs` | `TurnKeptOff<Creature>` in place of `KeptOff<Creature>` |
| `src/WhoCarried/Game/Patches.cs`, `src/WhoCarried/ModEntry.cs` | Patch on `Hook.BeforeSideTurnStart`, listed in `PatchClasses` |
| `src/WhoCarried/Core/KeptOff.cs`, `WhatIfBlock.cs` + their tests | Deleted in Task 3 (no callers left) |
| `tests/WhoCarried.Tests/TurnKeptOffTests.cs`, `HitSizesTests.cs` | New |
| `tests/WhoCarried.Tests/Referee/*.cs`, `RefereeTests.cs` | Turn windows, new truth, wider "must hold" |
| `CHANGELOG.md`, `docs/design/referee-findings.md` | Task 4 |

---

### Task 1: `TurnKeptOff` and `HitSizes`

**Files:** Create `src/WhoCarried/Core/TurnKeptOff.cs`, `src/WhoCarried/Core/HitSizes.cs`, `tests/WhoCarried.Tests/TurnKeptOffTests.cs`, `tests/WhoCarried.Tests/HitSizesTests.cs`. Nothing else changes (old `KeptOff` stays until Task 3).

**Produces:**

```csharp
namespace WhoCarried.Core;

[Flags] public enum KeptKinds { None = 0, Weak = 1, StrengthLoss = 2, Protection = 4, All = 7 }

/// <summary>One enemy hit's credit per kind (may be negative: a take-back), the block each one-kind-removed
/// version had before the hit (for the log), and whether every version's size was known.</summary>
public readonly record struct TurnKept(int Weak, int StrengthLoss, int Protection,
    int WeakBlock, int StrengthBlock, int ProtectionBlock, bool Counted)
{
    public int Of(KeptKinds kind); // Weak/StrengthLoss/Protection; throws on anything else
}

public sealed class TurnKeptOff<TKey> where TKey : notnull
{
    public TurnKeptOff(IEqualityComparer<TKey>? comparer = null);
    /// <summary>A turn starts: every version goes back to the real block and HP.</summary>
    public void TurnStarted();
    /// <param name="blocker">Whose block the hit meets (a pet's owner).</param>
    /// <param name="victim">Whose HP it takes (the pet), and whose credit it is.</param>
    /// <param name="sizes">Index = KeptKinds mask removed; [0] is the real hit. 8 entries; null = unknown.</param>
    public TurnKept Hit(TKey blocker, TKey victim, int block, int hp, IReadOnlyList<decimal?> sizes);
}

public static class HitSizes
{
    /// <summary>The hit's size in each version (index = KeptKinds mask removed), worked out from the game's
    /// figures; null where arithmetic can't (the real hit is 0 with Strength to add back, or a ×0 multiplier to
    /// remove). [0] is <paramref name="amount"/>.</summary>
    /// <param name="multiplier">Product of every multiplier on the hit (the game's), used with Strength.</param>
    public static decimal?[] FromFigures(decimal amount, IReadOnlyList<decimal> reductions, decimal removed,
        decimal multiplier, IReadOnlyList<decimal> protections);
}
```

Rules `Hit` follows (per call):
- For each mask m: version block = `max(0, block − dBlock[blocker][m])`, version HP = `dead[victim][m] ? 0 : max(0, hp − dHp[victim][m])`; mask 0 is the real one (differences 0). No state yet for a key this turn = differences 0.
- Size per mask: `sizes[m] ?? sizes[0]`. `Counted` = no null in `sizes`.
- Apply the game's rules per version: `blocked = min(block, size)`, block −= `(int)blocked`, loss = `min(hp, (int)(size − blocked))`, HP −= loss; at 0 HP the version is dead (skips later hits until `TurnStarted`).
- Store the new differences from the real version (real values = mask 0's after-values).
- `v(m)` for this hit = loss(m) − loss(0). Even shares in sixths per Global constraints; add to running totals per victim; round per Global constraints; return the changes. When `Counted` is false, the versions still update but the returned credits are 0 and the running totals don't change.
- `WeakBlock`, `StrengthBlock`, `ProtectionBlock` = the version-1, -2, -4 block before the hit.

`FromFigures`, for mask m with w = product of `reductions` in (0,1) when Weak is in m else 1, p = product of `protections` in [0,1) when Protection is in m else 1, s = Strength in m:
- if any multiplier being removed is 0 → null.
- if `amount > 0`: `(amount + (s ? removed × multiplier : 0)) / (w × p)`.
- if `amount <= 0`: when s and `removed > 0` → null; otherwise `0`.

- [ ] **Step 1: Write the failing tests.** `HitSizesTests`:
  - `FromFigures(12m, [0.75m], 4m, 0.75m, [])` → `[12, 16, 15, 20, 12, 16, 15, 20]` (the spec's 20-damage example).
  - `FromFigures(0m, [], 11m, 1m, [])` → `[0, 0, null, null, 0, 0, null, null]`.
  - `FromFigures(0m, [0.75m], 0m, 0.75m, [0m])` (Covered took it to 0) → index 4, 5, 6, 7 null; 0–3 are 0.
  - `FromFigures(6m, [], 0m, 0.5m, [0.5m])` → index 4 = 12, index 1 = 6.

  `TurnKeptOffTests` (keys are strings; `S(...)` builds the 8 sizes from `FromFigures`):
  - `TwoKindsSplitTheirOverlapEvenly`: one hit, block 0, HP 50, sizes of `FromFigures(12m,[0.75m],4m,0.75m,[])` → Weak 5, StrengthLoss 3, Protection 0 (exact 4.5 and 3.5; tie goes to Weak), `Counted`.
  - `ThreeKindsAddUpToTheBareHit`: base 21, Weak, 5 Strength removed, Guarded ×0.5, HP 100, block 0: sizes `[6, 8, 7.875, 10.5, 12, 16, 15.75, 21]` → Weak 4, StrengthLoss 3, Protection 8 (exact 23/6, 17/6, 50/6).
  - `AWhatIfDeathCreditsOnlyTheHpThereWas`: HP 15, block 0, three hits each with sizes `[0, 0, 10, 10, 0, 0, 10, 10]` → StrengthLoss 10, 5, 0 (total 15).
  - `ACreditIsTakenBackWhenTheyDieAHitLater`: HP 1, block 3, two hits sizes `[3, 4, 3, 4, 3, 4, 3, 4]` → Weak +1 then −1.
  - `AnotherEnemysHitMeetsTheWeakVersionsBlock` (finding 4): HP 50, block 10; hit 1 Weak `[6, 8, 6, 8, 6, 8, 6, 8]` (credit 0); hit 2 no Weak `[8 ×8]` → hit 2 credits Weak 2 (real: 8 into 4 → 4; without Weak: 8 into 2 → 6).
  - `BlockGainedMidTurnReachesEveryVersion` (finding 3): HP 50, block 10; hit 1 Weak `[6, 8, …]`; then `Hit` with block 14 (real 4 + gain 10): hit 2 Weak `[6, 8, …]` → hit 2 credits Weak 0 (real 6 into 14, without 8 into 12).
  - `TurnStartedResetsEveryVersion`: after a what-if death, `TurnStarted()`, the next hit is credited from full HP.
  - `AnUnknownSizeCreditsNothingButStillMovesTheVersions`: sizes with index 2 null → all credits 0, `Counted` false; a following known hit is measured from versions where index 2 took the real size.
  - `APetsHitUsesItsOwnersBlock`: `Hit("A", "pet", ...)` then `Hit("A", "A", ...)`: the owner's hit meets the block the pet's versions left.
  - `RoundingNeverDriftsMoreThanOneFromTheExactShare`: 50 hits of `[12,16,15,20,12,16,15,20]` on HP 10000 → Weak total 225, StrengthLoss 175 (exact 4.5 and 3.5 each).

- [ ] **Step 2: Run them; see the build fail** (`-- TurnKeptOff`, `-- HitSizes`): types not found.
- [ ] **Step 3: Write `HitSizes.cs` and `TurnKeptOff.cs`** to the rules above. Class comments in plain words: what a version is, why differences from the real values, what the even share is.
- [ ] **Step 4: Run them; all pass.** Then the full suite: nothing else changed.
- [ ] **Step 5: Commit** — `feat: damage kept off worked out per turn, every version, even shares (Core only)`.

---

### Task 2: The referee judges by turn and even shares

**Files:** Modify `tests/WhoCarried.Tests/Referee/Scenario.cs`, `Simulator.cs`, `Feed.cs`, `Generator.cs`, `Report.cs`, `tests/WhoCarried.Tests/RefereeTests.cs`.

**Consumes:** Task 1's `TurnKeptOff<int>`, `HitSizes.FromFigures`, `TurnKept`.

**Produces (namespace `WhoCarried.Tests.Referee`):**
- `SimRound` gains `IReadOnlyList<SimMidGain>? MidTurn = null`; `record SimMidGain(int AfterAttack, int Player, int Amount)` (applied in every play after that attack's hits; `Describe` writes "After Enemy 1's attack: A gains 5 block.").
- `record SimTurnStart(int Round)` sent to `seen` before a round's first attack; `SimBlockGain(int Player, int Amount)` (was `(int Player)`), sent for both between-round and mid-turn gains.
- `Simulator.TurnLosses(Scenario s, Without w) → int[][]` ([round][player]): HP lost in round r when that round alone is played with w removed, from the real state at its start (the earlier rounds played as they happened, then block cleared/kept and gained).
- `Feed.Truth(s) → decimal[][]` ([kind][player]): per round, the even share by **averaging the marginal over the six removal orders** of the three kinds (`TurnLosses` with each set), summed over rounds. Not the weights formula.
- `Feed.Credit(s) → int[][]`: plays with `Without.Nothing`; on `SimTurnStart` → `TurnStarted()`; on `SimHit` → sizes as `Tracker` builds them (below) and `Hit(victim, victim, h.Block, h.Hp, sizes)`, summing `Weak`/`StrengthLoss`/`Protection`. Block gains: nothing (the versions carry them).
  - sizes as `Tracker`: `HitSizes.FromFigures(h.Amount, weak<1 ? [h.Weak] : [], h.StrengthRemoved, h.Weak*h.Vulnerable*h.Protection, protection<1 ? [h.Protection] : [])`; each null entry for mask m is the game's figure from where the hit started, under `// Tracker: DebuffBonusTracker.DamageWithout`: `max(0, (h.Base + h.Strength − (m has Strength ? 0 : h.StrengthRemoved)) × (m has Weak ? 1 : h.Weak) × h.Vulnerable × (m has Protection ? 1 : h.Protection))`.
- `Mismatch(Kind, Player, int Mod, decimal Truth)`: listed when `|Mod − Truth| ≥ 1`; `TooMuch => Mod > Truth`.
- `Joint(Player, int Mod, int Truth)`: listed when the three credits' sum ≠ Σ rounds `TurnLosses(All) − TurnLosses(Nothing)`.
- `Generator`: `Open` also makes mid-turn gains (one round in four). `MustHold(seed)` returns `Open(seed)`; `IsMustHold` returns true for every scenario; keep both names (the report and tests use them).

- [ ] **Step 1: Update the tests first.**
  - Simulator: `SimulatorPlaysEachTurnFromItsRealStart` — A 15 HP, round 1 Enemy 1 (5 Strength removed) hits for 10 twice; round 2 same; `TurnLosses(Nothing)` = [[10],[5]], `TurnLosses(StrengthLoss)` = [[15],[5]] (round 1: the version without the Strength loss dies; round 2 starts from the real 5 HP, so both versions lose all 5).
  - `SimulatorAppliesMidTurnBlockToEveryPlay`: block gained after attack 0 shows in `Play` for every `Without`.
  - Feed: `TheThreeTogetherAddUpExactly` (was `TheThreeTogetherAreComparedWithTheBareAttack`): the 21-damage fight → truth 23/6, 17/6, 50/6; mod 4, 3, 8; `JointMismatches` empty.
  - `EachKindIsMeasuredWithTheOthersStillOn` → rename `EachKindGetsItsEvenShare`, same fight, checks the truth values above.
  - `AWhatIfDeathIsAKnownMismatch` → `AWhatIfDeathNowAgrees`: 15 HP, three hits of 10 taken to 0 → mod 15, truth 15, no mismatch.
  - `ShrinkerKeepsTheSameFailure`: keep, with a predicate that doesn't depend on a bug: `s => s.Rounds.SelectMany(r => r.Attacks).Any(a => a.Hits >= 2 && s.Enemies[a.Enemy].StrengthRemoved > 0)`; expect 1 player, 1 enemy, 1 round.
  - `KeptOffMatchesTheTruthOnFiveThousandFights`: unchanged loop, plus the joint check per fight in the same loop.
  - Coverage floor test: add floors (counts measured first, floors well under, comment with the counts) for fights with a death in some version, with `KeepsBlock`, with mixed enemies, with a mid-turn gain.
  - `ReportListsMismatchesUnderWhatTriggersThem`: drop the "Smallest example" check (nothing may mismatch now); keep the headings and `Not covered:`.
- [ ] **Step 2: Run `-- Referee`; see it fail** (build errors for the new members).
- [ ] **Step 3: Change the referee** as above. The report keeps its headings and adds a line "Turn windows: a what-if reaches one turn." under its heading block.
- [ ] **Step 4: Run `-- Referee` and the full suite; all pass.**
- [ ] **Step 5: Prove it.** In `TurnKeptOff`, temporarily give each hit's whole overlap to Weak (weights 6,0,0 / 0,…). Run `-- FiveThousand`: FAIL with a two-kind fight. Restore (`git checkout src/WhoCarried/Core/TurnKeptOff.cs`), PASS. Then temporarily skip the "dead version stays dead" rule: FAIL with a death. Restore. Copy both outputs into the report.
- [ ] **Step 6: Commit** — `test: the referee judges each turn by even shares; deaths, kept block and mixed enemies must hold`.

---

### Task 3: `Tracker` credits through `TurnKeptOff`

**Files:** Modify `src/WhoCarried/Game/Tracker.cs`, `Fight.cs`, `Patches.cs`, `src/WhoCarried/ModEntry.cs`, `src/WhoCarried/Core/RunStats.cs`, `src/WhoCarried/Core/LogReplay.cs`; delete `src/WhoCarried/Core/KeptOff.cs`, `WhatIfBlock.cs`, `tests/WhoCarried.Tests/KeptOffTests.cs`, `WhatIfBlockTests.cs`, and any `DebuffBonus`/`Protection` member (with its tests) left with no caller outside tests. Tests: `tests/WhoCarried.Tests/RunStatsTests.cs` or the existing replay test file (find where `RecordDebuffPrevented` and `Parse` are tested; add there).

**Consumes:** Task 1.

**Produces:**
- `RunStats.TakeBackDebuffPrevented(ulong playerId, SourceRef debuff, int hp)`: subtracts, entry floored at 0.
- `RunStats.TakeBackSupport(ulong giver, ulong recipient, SupportKind kind, int amount)`: subtracts from the same total `RecordSupport` adds to, floored at 0.
- Log lines (exact):
  - `{Where} {player} took back {N} via {id} ({label}) | {dealer} hit {victim} for {amount}, credited earlier this turn`
  - `LogReplay.TakeBackLine(giver, recipient, kind, amount, source)` = `{giver} took back {amount} {word} from {recipient} | {source}`
- `LogReplay.Parse` reads both and calls the take-back methods.
- `Tracker.OnSideTurnStart()` → `Fight.Now.KeptOff.TurnStarted()`; patch class on `Hook.BeforeSideTurnStart` (prefix, try/catch → `Tracker.LogError("BeforeSideTurnStart", e)` like the others), added to `ModEntry.PatchClasses` (the mod.log line becomes 26/26).

Enemy hit on a player or pet, in `OnBeforeDamage` (replacing the three `KeptOff` calls; Vulnerable "cost taken" untouched):
1. Gather as today: reducers (Weak-style), Strength parts and `removed` (only when `props.IsPoweredAttack()`, else 0), protectors (only when `_run != null`), `multiplier = DamageMultiplier(...)` when `removed > 0`.
2. `sizes = HitSizes.FromFigures(amount, reductions, removed, multiplier, protector multipliers)`; for each null entry m, when `baseDamage` is known: `DebuffBonusTracker.DamageWithout(_run, target, dealer, start + (m has Strength ? removed : 0), props, cardSource, leaveOut)` with `leaveOut` = the reducers' powers if m has Weak, plus the protectors' powers if m has Protection. Still null stays null.
3. `TurnKept kept = Fight.Now.KeptOff.Hit(blocker, target, block, hp, sizes)`. If `!kept.Counted` and any kind was present, log as today's "protection not counted" line, reworded `kept-off not counted | ... where it started wasn't seen`.
4. Weak: split `kept.Weak` between reducers by the existing log weights (`DebuffBonus.SplitIndexed` on the absolute value, sign kept), then `PartShares` per reducer; positive → `RecordDebuffPrevented` + today's "prevented" line (block note from `kept.WeakBlock`); negative → `TakeBackDebuffPrevented` + the "took back" line.
5. Strength loss: `ShareStrengthLoss` on `|kept.StrengthLoss|`, sign kept; same positive/negative handling (block note from `kept.StrengthBlock`).
6. Protection: split `|kept.Protection|` between protectors as `Protection.Shares` does today (logarithm, or evenly between ×0 ones), sign kept; positive → `Support(...)`; negative → a `TakeBackSupport` path with the take-back line.
7. `OnBeforeBlock` no longer touches `KeptOff` (versions carry block gains).

- [ ] **Step 1: Write the failing tests:** `TakeBackFloorsAtZero` (record 3, take back 5 → 0); `TakeBackSupportSubtracts`; `ReplayReadsTakeBacks` (a log with "prevented 4" then "took back 1" for the same player and debuff, and a "gave 5 protection" then "took back 2 protection" → replayed stats 3 and 3, equal to the live `RunStats` after the same calls).
- [ ] **Step 2: Run; see them fail.**
- [ ] **Step 3: `RunStats`, `LogReplay`, then `Tracker`, `Fight`, `Patches`, `ModEntry`; delete the dead code.**
- [ ] **Step 4: Build (0 warnings) and run the full suite; all pass.** `grep -n "KeptOff\." src/WhoCarried/Game/Tracker.cs` shows only `Hit` and `TurnStarted`.
- [ ] **Step 5: Hand-back:** list each `Tracker` line that builds sizes beside the `Feed.cs` line that mirrors it, and every difference.
- [ ] **Step 6: Commit** — `fix: damage kept off credits each kind its even share per turn; take-backs when a what-if death comes a hit later`.

---

### Task 4: Changelog, findings, report

**Files:** `CHANGELOG.md`, `docs/design/referee-findings.md`, `docs/design/specs/2026-11-15-kept-off-fixes-design.md` (status line only).

- [ ] **Step 1:** Run the report (`-- referee`); save its output beside the plan workspace.
- [ ] **Step 2:** Rewrite `referee-findings.md` for the owner: what was found (four findings, one paragraph each, kept short), what was decided and fixed (per turn, even split, take-backs), what the report shows now (copied counts), what is still not covered, and the command and commit. Plain full sentences, numbers exactly as printed.
- [ ] **Step 3:** `CHANGELOG.md`, under `## [Unreleased]` → `### Fixed`, one entry in the existing style, e.g.: "Damage kept off no longer counts more HP than a teammate had when they were about to die, and when two debuffs (or a debuff and a teammate's buff) cut the same hit, the HP they kept off together is now shared between them instead of going to nobody." Merge with today's multi-hit entry only if the file's style puts related fixes together.
- [ ] **Step 4:** Full suite passes; commit — `docs: findings after the fix; changelog`.

---

### Task 5: One look in a real game (controller, with the owner)

Before anything: `tasklist | grep -i SlayTheSpire2`; if running, ask the owner. Read the vault's `STS2-Console-Commands` and `STS2-Console-Testing-Recipes`. Build, `powershell -File tools/deploy.ps1`. One fight: a multi-hit enemy with Weak and Dying Star on it, a low-HP teammate with partial block. In the newest run's `events.log`: the "prevented" lines per kind add up to what the turn should give by hand; a take-back line if the teammate dies a hit later; `mod.log` 26/26 patches, no errors. Quit from the menu. Update the vault.
