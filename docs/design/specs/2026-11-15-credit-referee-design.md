# A referee for "damage kept off"

Date: 2026-11-15. Branch: `main` (at `dd73184`). Test code plus one behaviour-neutral refactor; nothing players see.

## Background

On 2026-11-15 a 5-player run showed 380 damage kept off by Dying Star, and the owner felt it was low. The number
matched the log, but one rule was wrong: on a multi-hit attack every hit was measured against the block on screen,
when the full-size hits would have used that block up. Two hits of 7 taken to 0 into 10 block credited 0, not 4.
Fixed in `dd73184` (`Core/WhatIfBlock.cs`).

It slipped through because every test of this maths is one hit with hand-picked block and HP. The bug only exists
across two hits. Two leftovers we already know about live in the same blind spot:

- A hit's credit is capped at the victim's current HP per hit, so a long attack that would have killed them can
  credit more than their HP.
- Weak and Strength loss on one enemy: each is measured with the other still on, so part of what they kept off
  together goes to nobody; on near-lethal hits they and Guarded can each claim the same HP.

This is a stats mod. Wrong numbers are the worst kind of bug it can have, and we found this one by feel.

## Goal

A test that knows the true answer without using the mod's rules, run over thousands of random fights, so that any
rule that goes wrong across hits fails with a small example.

Not goals (each can be its own piece of work later):

- Fixing what the referee finds. The first pass lists the mismatches; the owner chooses which to fix, since some
  are a judgement on who gets the credit.
- Bonus damage on players' own hits (Vulnerable, Strength given). Same idea pointed the other way; it needs enemy
  block and HP modelled too.
- Extra HP a Vulnerable player lost ("cost taken"). It sits in the same method and stays where it is.
- Logging every enemy hit so a real run can be audited from its log.
- An in-game checklist per stat.

## How it works

### 1. The true answer: play the fight twice

A small simulator in the test project (`tests/WhoCarried.Tests/Referee/`). It has no reference to `DebuffBonus`,
`Protection` or `WhatIfBlock`, and must not gain one: its value is that it gets to the answer another way.

A scenario is:

- Players: HP and starting block. Optionally a protective buff from a teammate (×0.5 like Guarded, ×0 like
  Covered) and Vulnerable (×1.5), which is background, not something being credited.
- Enemies: Weak or not (×0.75), Strength taken off for the turn (0 or more), own Strength (can be negative).
- Rounds: in each, a list of attacks in order (enemy, victim, base damage, number of hits), then block each
  player gains before the next round.

Playing it follows the game's rules for one hit: base plus Strength, times every multiplier, floored at zero;
block comes off first; what gets past is rounded down and comes off HP; a player at 0 HP takes nothing more.
How a fractional hit meets block (11.25 into 12 block) is checked against the decompiled game
(`E:\Claude\sts2-decompiled-v0.113.0`) before the simulator is written, and the finding is noted in the code.

The true "kept off" for one kind (Weak, Strength loss, or protection) is: HP each player loses when the fight is
played with that kind removed, minus HP they lose as it happened.

### 2. The mod's answer: the real crediting code, lifted out

Today the per-hit sums are pure (`DebuffBonus`, `Protection`), but the part that had the bug, the steps between
hits, is in `Tracker.OnBeforeDamage`, `CreditStrengthLoss` and `CreditProtection`, tied to the game's objects.
A test can't run it.

Move that sequence into one pure class in `Core` (working name `KeptOff`). For one enemy hit on a player it is
given plain numbers: who holds the block, block, HP, the hit's final damage, the Weak-style multipliers, the
Strength removed with the hit's multiplier and the game's "with the Strength back" figure if there is one, and the
protective multipliers with the unprotected damage if known. It owns the three `WhatIfBlock` ledgers and returns
the HP kept off per kind (per multiplier for Weak and protection, as now). A block gain is reported to it.

`Tracker` keeps everything that touches the game: reading powers, asking the game to recalculate, sharing a
kind's HP between the players who applied it, writing stats and log lines. Those stay as they are.

This must not change a single number or log line. `Fight` holds one `KeptOff` in place of the three ledgers.

### 3. The comparison

For each scenario the test plays the fight as it happened, hands every hit to `KeptOff` exactly as `Tracker`
would (the simulator supplies the same figures the game does), adds up what it credits per player and kind, and
compares with the true answer.

Two checks:

- **Each kind on its own.** Credit for a kind equals the true answer for that kind, per player. This is the one
  that would have caught the block bug.
- **All kinds together.** The three credits summed, against the fight played with all three removed. More than
  the truth means HP claimed twice; less means HP that went to nobody. Reported, never a failure on its own,
  because splitting an overlap is a judgement.

### 4. Random fights, small failures

No new dependency: `System.Random` with fixed seeds, so a failure is the same on every machine. About 5,000
scenarios per run, kept small enough to read (1 to 3 players, 1 to 3 enemies, 1 to 3 rounds, hits of 1 to 30,
1 to 7 hits per attack), and weighted towards the awkward cases: partial block, HP within one attack of zero,
hits taken exactly to zero, two kinds on one hit.

When a scenario fails, the test shrinks it before printing: it tries dropping a round, an enemy, a player, a
hit, a debuff, and lowering numbers, keeping each change that still fails. What is printed is the seed and the
smallest fight in plain words, with both answers:

```
seed 4127: Strength loss, player A: mod 0, truth 4
  A has 50 HP, 10 block. Enemy 1 lost 11 Strength.
  Round 1: Enemy 1 hits A for 7, twice.
```

### 5. Living with known mismatches

The suite has to stay green while leftovers are open, or a new failure hides among old ones.

- **Must hold** (part of the normal test run, fails the suite): scenarios drawn from the part of the space where
  the mod is believed right. At first that means nobody dies in any what-if, and the "all kinds together" check
  is not enforced.
- **Open ground** (`dotnet run --project tests/WhoCarried.Tests -- referee`, prints, never fails): the whole
  space. Each mismatch is put under a heading by what triggers it (a what-if death, two kinds on one hit, anything
  else), with a count and its smallest example.

When a leftover is fixed, its condition is taken off the "must hold" generator, so the fix is locked in.

## Proof that the referee works

Before it is trusted:

1. Put the block bug back (pass no what-if block in `KeptOff`). The "must hold" run fails, and the shrunk example
   is a multi-hit attack into partial block. Then restore it.
2. The open-ground run reports the HP cap and the Weak plus Strength-loss overlap. If it doesn't, either the
   referee is blind there or the leftover isn't what we thought; find out which.

## What gets handed back

- The pure `KeptOff` class with `Tracker` calling it, all existing tests passing, log lines unchanged.
- The referee: simulator, generator, shrinker, the two checks, and the open-ground run.
- `docs/design/referee-findings.md`: every kind of mismatch found, each with its smallest example, how often it
  came up, and whether it credits too much or too little. Nothing fixed.
- One real-game check for the refactor and for `dd73184`, which hasn't been seen in a game yet: a multi-hit
  enemy, a teammate with partial block, Dying Star; the log line ends "N left at full size" and the credit is the
  HP that would have got through. Console steps from the vault's testing recipes, with the owner not mid-run.

## Risks

- **The refactor moves live crediting code.** Unit tests can't run `Tracker`, so the guard is a move that is
  mechanical and reviewed line by line, the existing tests around it, and the real-game check above.
- **The referee shares my reading of the game.** If the simulator has a rule wrong (rounding, the order of
  Strength and multipliers), it and the mod can agree and both be wrong. The decompile check covers the rules it
  uses; anything it can't model (caps like Intangible, revives, enemies that change target when a player dies)
  is left out of scenarios, and listed in the findings file as not covered.
- **A flaky random test.** Seeds are fixed and printed; there is no time or machine input.

## Changelog

None. Nothing a player can see changes.
