# 17. The credit referee

- Status: Accepted
- Date: 2026-11-21

## Context

After the Dying Star bug the owner asked how to stop getting stats wrong.

## Decision

A test-only simulator plays random fights by the game's rules, as they happened and with kinds removed, and compares the true difference with the mod's credit. The simulator must not use the mod's crediting code. Spec: docs/design/specs/2026-11-15-credit-referee-design.md.

## Consequences

The referee's credit side currently mirrors Tracker by hand (tracked in [#4](https://github.com/huntlol-dev/Who-Carried/issues/4)).

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class Feed`** (`tests/WhoCarried.Tests/Referee/Feed.cs`)

  Hands each simulated hit to `TurnKeptOff{TKey}` the way `Tracker` hands it a real one (the credit side), and compares the credit with each turn played again every way from its real start (the truth side, which must not use the mod's crediting code). Keep each credit-side call in step with its Tracker method.

- **`namespace WhoCarried.Tests.Referee;`** (`tests/WhoCarried.Tests/Referee/Simulator.cs`)

  The game's rules this plays by, read from the decompiled game (v0.113):
- Each hit of a multi-hit attack is worked out and applied on its own; a target at 0 HP is skipped (CreatureCmd.Damage).
- Damage: base, plus additive modifiers (Strength), times every multiplier, floored at zero. It stays a decimal, 11.25 and not 11 (Hook.ModifyDamage).
- Block: blocked = min(block, damage); block goes down by (int)blocked, so 11.25 into 12 block leaves 1 (Creature.DamageBlockInternal).
- HP: what is left (damage - blocked) is rounded down and taken off HP, never below 0, so 11.25 into 10 block costs 1 HP (Creature.LoseHpInternal). This file is the answer key: it must not use the mod's crediting code.

- **`[Test]`** (`tests/WhoCarried.Tests/RefereeTests.cs`)

  Measured 2026-11-16 over the same 5,000 must-hold seeds (now the whole space): Weak 1,543, Strength loss 1,899, a teammate's buff 1,932 fights with a non-zero truth; 2,752 fights with a block-breaking multi-hit attack (floors 1,000 each); 4,609 with a player at 0 HP in some version of a turn (floor 2,000); 923 with block kept between rounds (floor 400); 937 with enemies that differ in Weak or Strength loss (floor 400); 2,100 with block gained mid-turn (floor 1,000). Measured 2026-11-21 over the same seeds: 1,027 fights where a player reaches 0 HP only in a what-if version, never as it happened (floor 400); 391 where nobody reaches 0 HP in any version (floor 150). The floors sit well under those counts, so editing the generator can shift them but not empty a kind.

