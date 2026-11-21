# What the referee found in "damage kept off", and what was done about it

Date: 2026-11-15, updated after the fix. Branch: `test/credit-referee`. All four findings are fixed in the game code
(commits `fb762e1`, `758239d`, `367d1e5`; the choices are in `docs/design/specs/2026-11-15-kept-off-fixes-design.md`).

The referee plays random fights twice: once as they happened, and once with Weak, Strength loss or a teammate's buff
taken away. The difference in HP lost is the true "damage kept off". It then hands the same hits to the mod's own
crediting code and compares. The "open ground" run covers 20,000 fights, including the awkward ones: players who reach
0 HP, players who keep block between rounds, and enemies that differ in their debuffs. The fights are random and
deliberately harsh, so the counts say how often the referee ran into a problem, not how often a player will.

## What the referee found (before the fix)

Counts are from the 20,000 open-ground fights before the fix.

**1. A what-if death.** The mod worked out each hit alone, capped at the HP the player had right then. It never asked
whether the player would still have had that HP in the fight without the debuff. So hits after a what-if death were
still credited, and a hit could be credited with HP the player lost anyway a hit later. 15,134 fights had a mismatch
here, 15,096 of them credited someone too much. The largest gap was 1,341 for one player in one fight (a buff credited
with 1,399 where the truth was 58).

**2. All three together.** Each kind was measured with the others still on, so HP that only two or three kinds
together kept off went to nobody. 351 of the 936 fights inside "must hold" (nobody reaches 0 HP, enemies alike, nobody
keeps block) credited too little. The largest gap was 54.

**3. Block kept between rounds.** When a player gained block, the mod forgot that the full-size hits would already have
used up some of the old block, and so counted too little. 6 fights under that heading were too little, and the largest
gap was 17. Any block gained on top of block still standing has the same effect.

**4. A debuff on some attackers only.** Weak was only measured on hits from Weak enemies, and Strength loss only on
hits from enemies that lost Strength. A later enemy without the debuff, hitting into the extra block the debuff had
left, was never measured. 3 fights under that heading were too little, and the largest gap was 4.

## What was decided and fixed

Lukas decided on 2026-11-15 to fix all four, with these rules:

- **Per turn.** Each enemy turn starts every what-if from the player's real HP and block. The what-ifs reach one enemy
  turn, not the whole fight.
- **A what-if HP and block for each version.** The mod keeps one what-if player for each way of removing a debuff or
  buff (and for removing them all). A hit's credit is the HP the what-if player lost on it minus what the real player
  lost, so a what-if death stops the credit, and the HP is counted once.
- **An even split.** HP that only two or three kinds together kept off is shared evenly between them, so their
  credits add up to what they kept off together. A kind's turn credit is also split between the players who applied it.
- **Take-backs.** If a what-if death comes a hit later than the credit, the later hit takes the credit back. A hit's
  credit can therefore be negative, and the log shows it as "took back". The totals never go below 0.
- **Every enemy hit counts.** A hit from an enemy without the debuff moves the what-if versions too, so finding 4 is
  covered. Gained block is added on top of the what-if difference, so finding 3 is covered.

Saved runs keep the numbers they had. Only new fights use the new rules.

## What the report shows now

The same open-ground run, after the fix (`-- referee`, output kept in
`.superpowers/sdd/2026-11-16-kept-off-fixes/referee-report-after-fix.txt`):

- Open ground: 20000 fights (seeds 0 to 19999).
- 0 had a player whose credit for one kind differs from the truth.
- 0 of the 20000 fights inside "must hold" had a player whose three credits together differ from each turn with all
  three removed.
- Credited someone too much: 0 fights. Credited someone too little: 0 fights.
- Every heading (a what-if death, block kept between rounds, a debuff on some attackers only, anything else) shows 0
  fights. "All three together" shows 0 claimed twice and 0 gone to nobody.

The referee now judges each turn by the even-share rule, so "the truth" in this report means that rule, not the
whole-fight difference used before.

## Still not covered, and known edges

Edges of the fix itself:

- **A take-back can land on someone else.** If who applied a kind changes in the middle of an enemy turn, a take-back
  can land on a different player than the one who was credited (floored at 0), so one player can lose a point another
  gained. This is rare and was accepted in the spec.
- **A heal during an enemy turn can make a kind's turn total negative.** A version that died stays dead while the real
  HP rises, so the spec's "a turn credit is never below 0" assumes no heals in the middle of a turn. The stat is floored
  at 0.
- **A take-back log line shows the amount asked for**, not what was actually removed after the floor at 0. Adding up
  events.log by hand can therefore come out higher than stats.dat in that case. Replay applies the same floor and
  matches stats.dat.
- **A hit whose attacker doesn't carry a kind can still earn that kind a share.** For example, Weak on one enemy left
  more block for the next enemy's plain hit. The mod gives that share to whoever applied that kind on the last hit this
  turn that carried it. Over the 5,000 must-hold fights, 19 HP in 8 fights (Weak 2, Strength loss 17, protection 0) had
  no earlier carrier that turn and stay unassigned (logged as "kept-off unassigned"). The whole-branch review explained
  this by reading the code, not by tracing a fight: rounding the fight's totals with largest remainders can move a
  leftover point from one kind to another. Example, in sixths: Weak has remainder 3, Strength loss 2 and protection 1,
  and Weak holds the one leftover point. A hit that carries only Strength loss and protection adds 2 and 4, so the
  remainders become 3, 4 and 5. The leftover points now go to protection and Strength loss, and Weak's rounded total
  drops by 1 on a hit that may have no Weak carrier this turn, so it is logged as unassigned (the reverse case adds 1).
  This needs all three kinds present. The same mechanism can print a "took back ... credited earlier this turn" line
  when nothing was credited this turn.
- **Pets.** The what-if block is the owner's and the what-if HP is the pet's. A pet's what-if death keeps its owner's
  block, which in a rare case can push a kind's turn credit below 0. The "who applied it earlier" memory is keyed by
  the owner (the blocker), so a pet and its owner share it. The pet's what-if death keeping its owner's block is not
  tested: the referee has no pets, so it checks neither.

The referee cannot see these, so nothing above says anything about them:

- pets (their HP, their owner's block)
- Unblockable hits
- damage caps (Intangible) and other caps in the game's damage sum
- revives
- enemies that change target when a player dies
- more than one debuff, buff or Strength-loss source on one hit, and how a kind's HP is split between the players who
  applied it
- attacks Strength doesn't apply to (unpowered attacks)
- hits whose starting damage the mod never saw (it logs "kept-off not counted" and credits nothing)
- buffs a player put on themself (the mod credits only teammates' buffs)
- bonus damage on players' own hits (Vulnerable, Strength given) and extra HP a Vulnerable player lost: other stats,
  outside this referee

It has also not been tried in a real game yet.

## How to produce the report again

```
"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- referee
```

It prints the same report every time, exits with code 0 and takes a few seconds. The full suite is the same command
without `referee` (506 tests). The report at commit `367d1e5` prints the numbers in the "What the report shows now"
section.
