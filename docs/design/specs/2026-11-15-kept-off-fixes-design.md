# Fixing what the referee found in "damage kept off"

Date: 2026-11-15. Builds on branch `test/credit-referee` (the referee, `docs/design/referee-findings.md`). Changes
what players see: yes, a little; changelog entry under the release after 2.1.0 (`[Unreleased]`).
Implemented on branch `test/credit-referee`.

## Background

The referee plays made-up fights twice (as they happened, and with a debuff or buff removed) and compares the HP
difference with what the mod credits. Inside the part of the space where the mod was believed right, 5,000 fights
matched exactly. Outside it, four kinds of mismatch came up:

1. **The per-hit HP cap credits too much.** Each hit is capped at the player's HP on its own, so hits that would
   have killed them are each credited up to their whole HP. Second shape: a hit is credited, then the player dies
   to the next hit anyway, so that HP was never saved.
2. **Kinds measured with each other still on credit too little.** Weak and Strength loss on one enemy (or either
   with a teammate's buff): each is measured with the other still on, so the HP they kept off together goes to
   nobody.
3. **Block gained on top of block still standing credits too little.** The mod forgets its what-if block whenever
   the player gains block.
4. **A debuff on only some attackers credits too little.** The what-if block is only updated by hits that carry
   that debuff, so another enemy's hit next is measured against the real block.

Lukas decided on 2026-11-15:

- Fix all four.
- The HP kept off together by two or three kinds is **split evenly** between them, so the kinds' credits add up to
  exactly what all of them together kept off (same spirit as the Poison split).
- What-ifs reach **one enemy turn**, not the whole fight. Each enemy turn starts every what-if from the player's
  real HP and block.

## Goal

For each enemy turn and each player, the three kinds' credits add up to the HP that turn would have cost with all
three removed, minus what it really cost; each kind's credit is its even share; and the referee checks both, on
fights with deaths, block kept between turns and mixed enemies.

Not goals:

- The split between players who applied the same kind (who applied which Weak). It stays as it is.
- Pets, damage caps (Intangible), revives, several debuffs of one kind on one hit in the referee: still not
  covered by the referee (the mod's code keeps handling them as now).
- Bonus damage on players' own hits, and "cost taken" for Vulnerable players.
- Saved runs. Their numbers stay as they were.

## The rule

### What a kind kept off in one enemy turn

For one player and one enemy turn, picture up to eight versions of the turn: as it happened, and with each set of
kinds removed (Weak; Strength loss; teammate's buff; each pair; all three). Every version starts from the player's
real HP and block at the start of the enemy turn and plays the same hits, each at its own size in that version,
with block coming off first and HP never below 0. A version where the player reaches 0 HP takes nothing more.

`Lost(S)` = HP lost in the version with the kinds in S removed.

Each kind's credit for the turn is its **even share**: the average, over every order the kinds present could be
removed in, of the extra HP removing that kind adds at that point. With two kinds A and B:

- A gets `(Lost(A) − Lost(none)) / 2 + (Lost(A,B) − Lost(B)) / 2`
- which is what A kept off on its own, plus half of what A and B kept off only together.

The shares add up to `Lost(all present) − Lost(none)`. A kind not present on any hit gets 0. A kind's turn credit
is never below 0 (removing a kind never makes a version lose less HP within a turn: no heals happen mid enemy turn).

Worked example (one hit, no block, plenty of HP): an enemy hits for 20, has lost 4 Strength, and is Weak. As it
happened: (20 − 4) × 0.75 = 12. Without Weak 16; without the Strength loss 15; without both 20. Weak alone kept off
4, Strength loss alone 3, together 8. The 1 HP overlap is split: Weak 4.5, Strength loss 3.5.

Covered (×0) with Weak: the hit does 0, still 0 without Weak, 15 without Covered, 20 without both. Weak's share is
half of the 5-point overlap (2.5), on a hit Covered fully absorbed. This follows from the even split and is accepted.

### Hit by hit

The mod credits as hits land, so the turn's credit is built from hits:

- Per player, keep the what-if **block and HP** for each version, from the start of the enemy turn.
- Each hit: work out its size in each version, apply it to that version's block and HP, and credit each kind its
  even share of this hit's differences in `Lost`.
- Summed over the turn, the hit credits equal the turn credits above exactly (the even share is a sum of
  differences, so it adds up hit by hit).
- A single hit's share can be **negative**: the player dies a hit later in one version than another. That takes
  back credit given earlier in the same turn, and the turn's total for the kind stays at or above 0.
- At the start of every turn (either side's: `Hook.BeforeSideTurnStart`, in v0.113 and v0.111), every version is
  set back to the real HP and block. This replaces "forget on block gain". An enemy hit during a player's own turn
  (a thorns-like reaction) gets that turn as its window.
- Each version is kept as its difference from the real block and HP, so anything that changes the real ones
  between hits (a block gain, a heal, self-damage) reaches every version too. A block gain during an enemy turn is
  therefore in every version's block (this fixes finding 3). A version at 0 HP stays at 0 until the next turn.
- Every enemy hit on the player updates every version, whichever enemy it comes from and whichever kinds it
  carries (this fixes finding 4).

### Halves

Stats are whole numbers. The even shares are whole sixths. Per player hit, keep each kind's exact running total
for the fight; after each hit, round the three running totals to whole HP so they add up exactly to the running
total of `Lost(all) − Lost(none)` (largest remainder; ties go Weak, Strength loss, buff), and credit each kind the
change in its rounded total. So each kind's credit for the fight is within 1 HP of its exact share, the three add
up exactly, and nothing waits for the end of a turn.

### Who gets a kind's credit

As now: Weak's share is split between the players whose Weak-style debuffs were on the attacker, Strength loss
between the players who took the Strength, a buff's between its givers. A negative hit share is split the same way
as a positive one. Known edge: if who applied a kind changes in the middle of an enemy turn and a hit share is
negative, one player can lose a point another gained. Rare (it needs a what-if death, a multi-hit turn, and a
change of applier mid-turn); accepted and written in the findings file.

## What the mod needs from the game

`Tracker` already gives `KeptOff` the hit's final damage, the Weak-style multipliers, the Strength removed with
its multiplier and the game's "with the Strength back" figure, and the protective multipliers with the
unprotected figure. For the eight versions it also needs each combination's size. Where it can be worked out from
those figures (dividing a multiplier back out, adding Strength back times the other multipliers), `KeptOff`
works it out; where it can't (a ×0 buff with the Strength back), `Tracker` asks the game to recalculate with
those powers left out, as it already does for one. The plan checks every combination against the game's
damage order in the decompiled source (`Hook.ModifyDamage`).

`Tracker` also needs the start of each turn: a new patch on `Hook.BeforeSideTurnStart` (present in both game
versions the mod supports).

Pets: the what-if block stays keyed on the owner (the pet's block is its owner's), the what-if HP on the creature
that was hit.

## Log lines

Each credited share keeps its line. A negative share reads, for example,
`took back 1 via WEAK_POWER (they'd have died a hit later anyway)`, so the log still adds up to the stat. The
existing "N left at full size" note keeps showing the what-if block of the version without that one kind.

## The referee

- **Truth changes to match the rule:** each enemy turn played in every version from the real start of that turn,
  each kind's even share of the turn, summed over the fight.
- **"Must hold" widens:** deaths, block kept between turns and mixed enemies all come off its conditions. The
  "all together" check becomes part of "must hold": the three kinds' credits add up to `Lost(all) − Lost(none)`
  per turn, exactly.
- `ShrinkerKeepsTheSameFailure` and the test that pins the old what-if-death mismatch change with the fix.
- The open-ground report keeps running; anything it still shows goes in the findings file, which is rewritten
  after the fix.

## Order of work

1. Land the referee on `main` (it is ready) and do its real-game check (plan task 6), so a disagreement between the
   simulator and the game shows up before any crediting code changes.
2. The new rule in `Core`, referee truth changed to match, "must hold" widened, all must pass.
3. `Tracker`: the turn-start hook, the extra recalculations, the log lines.
4. One real-game check: a multi-hit enemy with Weak and Dying Star on it, a low-HP teammate.
5. Changelog and findings file.

## Risks

- **This changes live crediting code more than any fix so far.** The guard is the referee (now checking deaths
  and overlaps exactly) and a real-game check. The referee's truth changes in the same work, so it gets its own
  review: it must still be written without the mod's code.
- **More recalculations per hit.** Up to seven versions per hit instead of three; most are arithmetic. The plan
  checks the game is not slowed (the recalculation path already runs per hit).
- **Numbers go down in near-death turns.** Most runs barely move; one fight with a low-HP teammate taking a
  multi-hit attack can drop noticeably. Saved runs keep their numbers.

## Changelog

Under 2.1.0, "Fixed", in plain words, for example: "Damage kept off no longer counts more HP than a teammate had
when they were about to die, and when two debuffs cut the same hit the HP they kept off together is now shared
between them instead of going to nobody."
