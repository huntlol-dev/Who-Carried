# What the referee found in "damage kept off"

Date: 2026-11-15. Branch: `test/credit-referee`. Nothing here has been fixed. This is a list to choose fixes from.

The referee plays random fights twice: once as they happened, and once with Weak, Strength loss or a teammate's buff
taken away. The difference in HP lost is the true "damage kept off". It then hands the same hits to the mod's own
crediting code and compares. The "open ground" run used here covers 20,000 fights, including the awkward ones.

How to read the counts:

- They count the referee's random fights, not real runs. The random fights are deliberately harsh (up to 3 rounds of
  up to 4 attacks of up to 7 hits each), and 15,134 of the 20,000 had a mismatch where a player reached 0 HP in at
  least one version of the fight. The counts say how often the referee ran into each problem, not how often a player
  will.
- Each fight is counted under the first heading that fits it, in this order: a what-if death, block kept between
  rounds, a debuff on some attackers only, anything else. So the later headings only count fights where nobody died.
- "Largest gap" is the biggest difference, for one player in one fight, between what the mod credited and the truth.

**Anything else: 0 fights.** The report also lists what the fights with a mismatch contain:

- 15,096 fights credited someone too much. All 15,096 had a player reach 0 HP in some version of the fight.
- 139 fights credited someone too little. Every one of them had a player who keeps block between rounds (101) or
  enemies that differ in Weak or Strength loss (81), or both. None had neither.

So every per-kind mismatch happened in a fight with the condition of finding 1, 3 or 4 below. Finding 2 comes from the
separate joint check of the three kinds together. That each one is caused by
the problem the finding describes is an inference: it rests on that condition being present and on the smallest
examples, which are worked through by hand below. The report does not show the cause of each fight.

## 1. A what-if death: credit for HP the player would not have had to lose

**Too much.** 15,134 of the 20,000 fights had a mismatch under the "A what-if death" heading. 15,096 of them credited
someone too much, and 130 credited someone too little (a fight can do both; the note at the end of this section
covers the 130). The fights that credited too much, by kind:

| Kind | Fights | Largest gap |
|---|---|---|
| Weak | 7,237 | 54 |
| Strength loss | 7,830 | 409 |
| A teammate's buff | 8,312 | 1,341 |

The mod works out each hit on its own: how much more HP this hit would have taken without the debuff or buff, up to
the HP the player has right now. It never asks whether the player would still have had that HP left in the fight
without the debuff or buff. The examples show two shapes of this.

**First shape: hits after the what-if death are still credited.** The smallest example the report printed for Strength loss (shrunk from seed 11101), player A: mod 2, truth 1.

```
A has 1 HP, 0 block.
Enemy 1 lost 1 Strength.
Round 1: Enemy 1 hits A for 1, twice.
```

Each hit does 0 damage, so A loses nothing. Without the Strength loss, the first hit of 1 would have taken A's last
HP, and the second hit would have found A already at 0. So 1 HP was kept off. The mod credits each hit with 1 HP,
because A still had 1 HP before each of them: 2 in all.

The same thing in bigger numbers, from the test suite: A has 15 HP. Three hits of 10 were taken to 0 by Strength
loss. Only 15 HP could have been lost, but the mod credits 30.

**Second shape: credit for HP the player lost anyway a hit later.** The smallest example the report printed for Weak
(shrunk from seed 5822), player A: mod 1, truth 0.

```
A has 1 HP, 3 block.
Enemy 1 is Weak.
Round 1: Enemy 1 hits A for 4, twice.
```

With Weak each hit does 3. The first uses up the 3 block, and the second takes A's last HP. Without Weak, the first
hit of 4 would have gone 1 past the block and taken A's last HP right away. A dies either way, so Weak kept off
nothing. The mod credits 1 HP for the first hit, because on its own that hit would have cost 1 more HP. In the fight
without Weak, A still had that 1 HP when the first hit landed, so this credit is not given after a what-if death. It
is wrong only because of what happens next: the second hit takes the same 1 HP for real.

The report does not say how many fights have each shape.

**What a player would see.** A "damage kept off" total that is too high, for the player who applied the Weak,
removed the Strength or gave the buff. It happens when the player being hit would have died without it, or died a hit
later anyway. Each hit can be credited with up to the player's current HP, even though in all only the HP the player
had could have been kept off.

The largest gap, 1,341, is in seed 330 (the report prints only its seed). Its contents below were read by hand: to
reproduce them, build the open-ground fight for seed 330 with the generator and print it with the scenario's plain-words
description. Player A has 58 HP, 18 block, a teammate's buff
that takes enemy hits to 0, and is Vulnerable. One enemy with 6 Strength hits A 36 times over two rounds. A loses no
HP. Without the buff A would have lost all 58. The mod credits the buff with 1,399, the truth is 58.

**What fixing it would involve.** One change covers both shapes. Keep a what-if HP for each player, next to the
what-if block the mod already keeps since commit dd73184. Credit each hit with the HP the what-if player lost on it,
minus the HP the real player lost on it. This is a correction.

Done by hand on the two smallest examples, the credits add up to the truth:

- Seed 11101 (first shape): the real player loses 0 on both hits. The what-if player loses 1 on the first hit and 0 on
  the second, because the what-if HP is gone. Credits 1 and 0: 1 in all, which is the truth.
- Seed 5822 (second shape): on the first hit the what-if player loses 1 and the real player 0, so the credit is 1. On
  the second hit the what-if player has no HP left and loses 0, while the real player loses 1, so the credit is -1.
  The two add up to 0, which is the truth.

This was worked through only for these two examples. It was not run against the other fights.

The cost: a single hit's credit can be negative, because a later hit takes back credit given on an earlier one. A log
line for that hit could read "prevented -1". If that is unwanted, only the fight's total can be shown. Fixing the first
shape alone, by stopping credit once the what-if player is at 0 HP, would leave the second shape in place.

A note on this heading: it also holds 130 fights where the mod credited too little (by kind: Weak 39, Strength loss
84, a teammate's buff 21, which add up to more than 130 because one fight can be in several; largest gaps 10, 39 and
29). Their smallest examples are findings 3 and 4 below in fights where someone also reached 0 HP: the Weak and
Strength loss examples have a second enemy without the debuff, and the buff example has a player who keeps block
between rounds.

## 2. All three together: HP that only the three together kept off goes to nobody

**Too little.** It came up in 351 of the 936 fights that are inside "must hold" (fights where nobody reaches 0 HP,
enemies are alike and nobody keeps block). The mod's figure for each kind on its own was right in all of them: these
are exactly the fights the "Anything else" heading would hold, and it has 0.

| Kinds in the fight | Fights | Largest gap |
|---|---|---|
| Weak, Strength loss and a teammate's buff | 124 | 54 |
| Strength loss and a teammate's buff | 95 | 52 |
| Weak and Strength loss | 67 | 30 |
| Weak and a teammate's buff | 65 | 24 |

Each kind is measured with the others still on. The part of the damage that only goes away when they are all taken
off is not counted for any of them.

The smallest example the report printed for Weak and Strength loss (shrunk from seed 3460), player A: mod 0, truth 1.

```
A has 2 HP, 0 block.
Enemy 1 is Weak.
Enemy 1 lost 1 Strength.
Round 1: Enemy 1 hits A for 1, once.
```

As it happened, the hit does 0. Without Weak it still does 0, because the Strength loss takes it to 0. Without the
Strength loss it does 0.75, which rounds down to 0 HP. So each of them on its own kept off nothing, and the mod is
right to credit 0 to each. But without both, the hit does 1, so together they kept off 1 HP, and nobody is credited
for it.

In bigger numbers, from the test suite: A has 100 HP and a teammate's buff that halves damage. The enemy is Weak and
lost 5 Strength, and hits A for 21 once. A loses 6. Weak on its own kept off 2, the Strength loss 1 and the buff 6:
9 in all. Without all three, the hit would have cost 21, so together they kept off 15. 6 HP went to nobody.

**What a player would see.** Each player's own "damage kept off" is right for what their debuff or buff did on its
own. But when two or three of them land on the same hits, the totals added up are lower than the damage they really
kept off together. In the example above it is 6 of 15 on one hit. The largest gap the referee saw was 54 for one
player in one fight.

**What fixing it would involve.** Decide who gets the HP that only the kinds together kept off, for example split
between them by how much each shrank the hit. This is a judgement about who gets credit, not a correction: each
kind's own figure is already right.

**What the referee did not see here.** The spec also expected the opposite case: near-lethal hits where two kinds
claim the same HP. The report shows "Claimed twice (mod more than the truth): 0 fights.", so no kinds claimed the same HP in
the fights inside "must hold". But the three together are only checked inside "must hold", so the referee never looked at near-lethal
hits for this. Finding 1 is a different problem: there one kind claims more than was kept off, on its own.

## 3. Block kept between rounds: the mod forgets the what-if block when block is gained

**Too little.** 6 fights under this heading, all of them too little (by kind: Weak 2, Strength loss 4, a teammate's
buff 1, which add up to more than 6 because one fight can be in several; largest gaps 8, 17 and 8). The 2 Weak fights
may belong to finding 4 instead: the smallest Weak example is a finding 4 fight (see below). In all, 101 fights that
credited someone too little had a player who keeps block between rounds; most of them are counted under finding 1,
because a player also reached 0 HP in them.

Since commit dd73184 the mod remembers that the full-size hits would have used up more block than the real ones did.
When a player gains block, it forgets this and starts again from the block on screen. That is right when old block is
cleared at the end of the round. It is wrong for a player who keeps block between rounds, because the old block is
still underneath and the full-size hits had already used some of it.

The smallest example the report printed for Strength loss (shrunk from seed 12278), player A: mod 1, truth 2.

```
A has 3 HP, 35 block.
A keeps block between rounds.
Enemy 1 has 6 Strength.
Enemy 1 lost 1 Strength.
Round 1: Enemy 1 hits A for 1, once.
After round 1: A gains 22 block.
Round 2: Enemy 1 hits A for 7, 4 times.
```

As it happened, the first hit does 6, leaving 29 block, and with the 22 gained A has 51. The four hits of 12 take
that to 3, and A loses no HP. Without the Strength loss, the first hit does 7, leaving 28 block, and with the 22
gained A would have had 50. The four hits of 13 would take that to 11 and then go 2 past it: 2 HP. The mod forgot the
1 block difference from round 1 when A gained block, so it measured from 51 and found only 1 HP.

The smallest examples for the other two kinds under this heading: the teammate's buff one (seed 14438) is this same
problem. The Weak one (seed 9781) is really finding 4: it has a single round and no block gained, and its second
enemy is not Weak. It is listed here only because its player keeps block, which puts it under this heading first.

**What a player would see.** The "damage kept off" by debuffs and buffs on a player is too low by the block that the
earlier, smaller hits saved before a block gain, whenever later hits break through. The mechanism is any block gained on
top of block still standing after hits, so it is not limited to blocks kept between rounds: any block gain while earlier
block is still standing has the same effect. The largest gap under this heading was 17.

**What fixing it would involve.** When a player gains block, keep the what-if difference
and add the new block on top, instead of forgetting it. This is a correction.

## 4. A debuff on some attackers only: a later enemy without the debuff is not measured

**Too little.** 3 fights under this heading, all of them too little (by kind: Weak 1, Strength loss 2; largest gaps 4
and 4). In all, 81 fights that credited someone too little had enemies that differ in Weak or Strength loss; most of
them are counted under findings 1 and 3, because a player also reached 0 HP or kept block in them.

When a Weak enemy, or one that lost Strength, hits a player, the smaller hit leaves more block standing. If another
enemy without the debuff hits the same player next, in the fight without the debuff that block would already have
been used, so this hit would have cost more HP. The mod only measures Weak on hits from Weak enemies, and Strength
loss on hits from enemies that lost Strength, so this HP is credited to nobody.

The smallest example the report printed for Strength loss (shrunk from seed 5497), player A: mod 0, truth 1.

```
A has 2 HP, 4 block.
Enemy 3 lost 1 Strength.
Round 1: Enemy 3 hits A for 1, once.
Round 1: Enemy 2 hits A for 4, once.
```

As it happened, Enemy 3's hit does 0, so A still has 4 block, and Enemy 2's hit of 4 is fully blocked. Without the
Strength loss, Enemy 3's hit of 1 would have left 3 block, and Enemy 2's hit would have gone 1 past it: 1 HP. The mod
credits 0, because Enemy 2 lost no Strength, so its hit is never measured.

The Weak example (shrunk from seed 447) is the same, with a Weak enemy hitting twice for 6 into 27 block and then an
enemy that is not Weak, with 3 Strength, hitting four times for 1: player A, mod 0, truth 1.

**What a player would see.** The "damage kept off" by Weak or Strength loss is too low when an enemy without the
debuff attacks the same player later in the same turn and breaks through. The largest gap under this heading was 4.

**What fixing it would involve.** Let the what-if block follow every enemy hit on the player, including hits from
enemies without the debuff, and credit the debuff with what those hits would have cost. This is a correction: that HP
really was kept off by the debuff.

## Not covered

The referee cannot see these, so nothing above says anything about them:

- pets (their HP, their owner's block)
- Unblockable hits
- damage caps (Intangible) and other caps in the game's damage sum
- revives
- enemies that change target when a player dies
- more than one debuff, buff or Strength-loss source on one hit, and how a kind's HP is split between the players who
  applied it
- attacks Strength doesn't apply to (unpowered attacks)
- hits whose starting damage the mod never saw (it logs "protection not counted" and credits nothing)
- buffs a player put on themself (the mod credits only teammates' buffs)
- bonus damage on players' own hits (Vulnerable, Strength given) and extra HP a Vulnerable player lost: other stats,
  outside this referee

## How to produce the report again

```
"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- referee
```

It prints the same report every time. The report at the commit that adds this wording prints exactly the numbers in this
file. It exits with code 0 and takes a few seconds.
