# 3. How bonus damage, damage kept off and shared piles are measured

- Status: Accepted
- Date: 2026-11-21

## Context

Players argue over the numbers, so bonus damage (Vulnerable, Strength given), damage kept off (Weak, Strength loss, teammates' protection), shared Poison and Doom piles, absorb layers and heals all need rules that add up and can be checked.

## Decision

Every credit is HP that really changed: the hit as it happened compared with the same hit without the effect, after the same block, capped at HP. Shares are whole points that add up exactly (largest remainder, exact ties taking turns). Damage kept off is worked out per enemy turn over what-if versions of the turn and split evenly between the kinds (the Shapley value), with take-backs when a later hit shows earlier credit was wrong.

## Consequences

The maths lives in pure Core classes with unit tests and the referee ([ADR 17](0017-credit-referee.md)). Overlaps between effects are split, never counted twice.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public sealed class AbsorbLedger`** (`src/WhoCarried/Core/AbsorbLedger.cs`)

  Damage a layer between block and HP ate, per creature, while a hit is being worked out. Mods add such layers (an armour a hit spends before it reaches HP); the game settles them all in one place, so what they took is measured there without knowing what they are. Each creature's total is taken once, by the hit that caused it. Creatures are held by reference: two of the same kind are never the same entry.

- **`public void Add(object target, decimal amount, string? layer = null)`** (`src/WhoCarried/Core/AbsorbLedger.cs`)

  A layer took `amount` off what this creature was about to lose. Anything that added to the hit instead is ignored, so it can't cancel out a layer that did eat some. 
  - `layer`: What ate it, if the game says; only for the log.

- **`public static bool CountsOn(bool enemy, bool gameContentActed) => !(enemy && gameContentActed);`** (`src/WhoCarried/Core/AbsorbLedger.cs`)

  Whether what a layer took off counts as armour. The comment said "The game's own content only caps HP loss on enemies (Slippery, Hardened Shell): that isn't block anyone knocked off. On players every layer counts, as the absorb spec decided." Checked against v0.113 on 2026-11-21, that is not true: Buffer, Intangible, Tungsten Rod and Beating Remnant also cut HP loss, on players, and The Boot changes it too. So on a player those count as damage the player blocked (and towards Wall), which the absorb spec, written about mods' armour, never considered. Not yet seen in a real game.

- **`public static class AmplifierParts`** (`src/WhoCarried/Core/AmplifierParts.cs`)

  The base game strengthens Vulnerable and Weak from inside their own damage maths: Paper Phrog and Cruelty (the hitter's), Paper Krane (the victim's) and Debilitate (a debuff with its own appliers). These split a debuff's multiplier into additive parts, so each part's HP goes to whoever it belongs to. Null when the parts don't rebuild the multiplier the game itself returned: the caller then credits it all to the debuff, as before.

- **`public static int Bonus(decimal modifiedAmount, decimal multiplier, int blocked, int hpRemoved)`** (`src/WhoCarried/Core/DebuffBonus.cs`)

  Extra HP a hit removed because of one debuff multiplier: HP it actually removed minus HP it would have removed without that multiplier, after the same block. Killing blows and Intangible-style caps get nothing extra. 
  - `modifiedAmount`: The hit's final damage, before block. 
  - `multiplier`: The debuff's multiplier for this hit (1.5 for plain Vulnerable). 
  - `blocked`: Damage the target's block absorbed. 
  - `hpRemoved`: HP the hit actually removed (overkill excluded).

- **`public static int[] Bonuses(decimal modifiedAmount, IReadOnlyList<decimal> multipliers, int blocked, int hp...`** (`src/WhoCarried/Core/DebuffBonus.cs`)

  Extra HP a hit removed because of all its debuff multipliers together (Vulnerable and Flanking on one hit), shared between them by how much each multiplies (by logarithm, the even-handed split for multipliers that compound), so the shares add up to exactly the extra and no damage is claimed twice. Share i goes with multiplier i; multipliers of 1 or less get nothing.

- **`public static IReadOnlyDictionary<ulong, int> Split(int amount, IReadOnlyList<(ulong Player, int Weight)> w...`** (`src/WhoCarried/Core/DebuffBonus.cs`)

  Shares `amount` between players by weight (stacks each applied). Whole numbers that add up to the amount: floors first, then the leftover points go to the largest remainders (ties: earlier in the list).

- **`public static bool Lands(bool isPlayer, bool fightEnding) => isPlayer || !fightEnding;`** (`src/WhoCarried/Core/Healing.cs`)

  Whether the game goes through with a heal: it skips a pet's (not a player's) while the fight is ending.

- **`public static int[] Split(int restored, IReadOnlyList<int> playerStacks, int totalStacks)`** (`src/WhoCarried/Core/Healing.cs`)

  HP a stacking heal (Regen) restored, shared by each player's stacks still on it (share i goes with player i). Stacks no player put on (a relic's, or from before a resume) keep their part, and it goes to nobody.

- **`public static class HitSizes`** (`src/WhoCarried/Core/HitSizes.cs`)

  How big one enemy hit would have been in each version of the turn (see `TurnKeptOff{TKey}`), worked out from the game's figures: Weak undone by dividing by its multipliers, Strength loss by adding back what was taken off (times the hit's multipliers), a teammate's protection by dividing by its multipliers. Where arithmetic can't say (a hit already at 0), the size is null and `Tracker` asks the game.

- **`public void TakeBackDebuffPrevented(ulong playerId, SourceRef debuff, int hp)`** (`src/WhoCarried/Core/RunStats.cs`)

  HP credited as prevented earlier in an enemy turn that a later hit showed wasn't (the player would have died a hit later anyway). Never takes the entry below 0.

- **`public sealed class SharedPile`** (`src/WhoCarried/Core/SharedPile.cs`)

  One Poison or Doom pile on one enemy, and whose it is. Each player's stacks are their share; when the pile shrinks, every share shrinks by the same factor, so the proportions only change when stacks are added. Damage the pile deals is split by the players' shares in whole points: everyone rounded down, the spare points to the largest fractions, and exact ties take turns (the first goes to whoever stacked first, then the turn passes to the player after each tie's winner). Stacks no player applied shrink with the rest but take no part in the split.

- **`public sealed class StackLedger`** (`src/WhoCarried/Core/StackLedger.cs`)

  Who put the stacks into one debuff on one enemy, in the order they went on. Duration debuffs (Vulnerable, Weak) wear off one stack a round; the oldest stacks go first. New stacks always join the back and wearing off always takes from the front, so trimming only when a hit needs the split gives the same answer as following every tick.

- **`public void SyncTo(int amount)`** (`src/WhoCarried/Core/StackLedger.cs`)

  Matches the queue to the stacks the enemy actually has: the oldest wear off first. If it has more than were seen (applied before a Save & Quit resume), the unseen ones count as the oldest and belong to no player.

- **`public static int BonusBesideDebuffs(decimal amount, decimal gifted, decimal multiplier, decimal debuffs, i...`** (`src/WhoCarried/Core/StrengthGift.cs`)

  `Bonus` on a hit whose debuffs (Vulnerable) are credited a bonus too, held to what's left of the two's joint gain once theirs is taken. Each claim is worked out after block on its own, so past block the two could otherwise add up to more than the hit removed. 
  - `debuffs`: The product of the multipliers of the debuffs credited on this hit (1 if none). 
  - `debuffClaimed`: The HP those debuffs were credited on this hit, all players' shares together.

- **`public sealed class TurnKeptOff<TKey> where TKey : notnull`** (`src/WhoCarried/Core/TurnKeptOff.cs`)

  The HP that Weak, Strength loss and teammates' protection kept off enemy hits, worked out per turn. 

A version is the current turn played again with some of the three kinds taken away: eight of them, one per set removed (index = `KeptKinds` mask), version 0 being what really happened. Every enemy hit is applied to all eight with the game's rules, so a bigger hit in one version leaves less block and HP there for the next hit, a death there stops later hits counting, and so on. Versions start the turn at the real block and HP. 

Each version is kept as its difference from the real block and HP, not as its own numbers: block gained, healing and anything else the game does between hits then reach every version without being told about it, because the caller passes the real block and HP each hit. 

The even share: what the three kinds kept off together (HP lost with all removed minus HP really lost) is split so each kind gets its average extra over every order of taking them away (the Shapley value). It is kept in whole sixths per victim, so nothing is lost to rounding, and the running totals are rounded to whole HP so they add up; a hit's credit is the change in a kind's rounded total, which can be negative when a later hit takes back what an earlier one showed.

- **`private static long EvenShareInSixths(int[] loss, int k)`** (`src/WhoCarried/Core/TurnKeptOff.cs`)

  Six times kind `k`'s even share of this hit: its extra HP lost when removed first (weight 2), second after either other kind (1 each) or last (2), the six orders of removing three kinds. v(S) = HP lost with S removed minus HP really lost.

- **`public sealed class TurnSplit<TKey, TSplit> where TKey : notnull where TSplit : class`** (`src/WhoCarried/Core/TurnSplit.cs`)

  Who a kind of damage kept off goes to when a hit doesn't carry that kind. `TurnKeptOff{TKey}` can give a kind a share on such a hit: an earlier, weakened hit left more block standing really than in the version without it, so this plain hit costs more there. Per key (the one whose block is used, so a pet and its owner share one), this keeps the last split of the kind's appliers seen this turn (one instance per kind), and hands it back for a hit that has none of its own.

- **`internal static class AbsorbLayers`** (`src/WhoCarried/Game/AbsorbLayers.cs`)

  Some mods put a layer between block and HP: an armour a hit spends before it reaches the creature. The game settles every such layer in one place (see `ModifyHpLostPatch`), so what they ate is measured there, for any mod, without knowing what the layer is. It counts as block: protection a hit spent, rather than HP anyone lost.

- **`public static void OnDamageCalculated(Creature target, Creature? dealer, decimal damage, ValueProp props, d...`** (`src/WhoCarried/Game/DebuffBonusTracker.cs`)

  The game just worked out a real hit's final damage (see `ModifyDamagePatch`). The mod's own recalculations (`DamageWithout`) never ask for every modifier at once, so they don't land here.

- **`public static void AdjustStrengthLoss(Creature enemy, ulong player, int delta)`** (`src/WhoCarried/Game/DebuffBonusTracker.cs`) · also a comment in the code

  Lasting Strength a player took off an enemy (Malaise). Negative Strength from a player adds to it; a temporary Strength-down debuff from that player takes its own amount back out, because it lowered Strength the same way and is counted on its own.

- **`public static IReadOnlyList<(ulong Player, int Weight)> Weights(PowerModel power)`** (`src/WhoCarried/Game/DebuffBonusTracker.cs`)

  How to share what this debuff did on a hit right now: each player's stacks still on the enemy (the oldest wear off first). If no player's stacks are left (all applied before a Save & Quit resume), the power's own applier gets it all; failing that, everyone who ever stacked it, by how much.

- **`[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]`** (`src/WhoCarried/Game/Patches.cs`)

  The game's damage calculation, run for previews as well as real hits. For a real hit (every modifier, no preview) this remembers the damage it started from, which BeforeDamageReceived doesn't pass: the result is floored at zero, so it's the only way to tell how big a hit was that Strength loss took to nothing.

- **`[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyHpLost))]`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  The game's HP-loss calculation: the one place every layer between block and HP settles, whoever added it. What a layer ate is the difference between what went in and what came out (see `AbsorbLayers`). Runs last of all the patches on this method, so it sees what other mods' layers left behind.

- **`internal static class StrengthGifts`** (`src/WhoCarried/Game/StrengthGifts.cs`)

  Strength players gave each other in the fight in progress: lasting Strength in a ledger (kept in `Fight`, since a player's creature outlives the fight but its Strength doesn't), temporary Strength read live from the buffs on the attacker. Mirrors how Strength taken off enemies is tracked. Only reads game state.

- **`ulong from = Giver(applier, recipient, owner, change) ?? recipient;`** (`src/WhoCarried/Game/StrengthGifts.cs`)

  One buff holds every stack, and it names only whoever applied it first, so each stack's giver is kept here.

- **`if (from != recipient) Adjust(owner, from, -change);`** (`src/WhoCarried/Game/StrengthGifts.cs`) · also a comment in the code

  Its Strength arrives as a StrengthPower change too; the buff itself is read live, so take it back out here.

- **`private static ulong? Giver(Creature? applier, ulong recipient, Creature owner, int change)`** (`src/WhoCarried/Game/StrengthGifts.cs`)

  Who gave this change: another player named as applier; or, for a positive change the player gave themselves, a teammate's buff on them acting at a turn boundary (Ritual from a potion thrown at them). Temporary Strength wearing off names the player themselves and lowers Strength, so it never reaches a teammate's gift.

- **`int recorded = Fight.Now.TemporaryStrength.TryGetValue(p, out Dictionary<ulong, int>? parts) ? parts.Values...`** (`src/WhoCarried/Game/StrengthGifts.cs`)

  Each giver's stacks, scaled to what the buff holds now; a buff applied before the mod saw it (a resumed fight) falls back to the one applier it names.

- **`if (absorbed > 0) _stats.RecordDamage(who.PlayerId, who.Source, 0, absorbed);`** (`src/WhoCarried/Game/Tracker.cs`)

  The pile's ticks are shared by who owns it; armour they chewed through isn't split, it's one number.

- **`public static void OnBeforeDamage(Creature target, decimal amount, ValueProp props, Creature? dealer, CardM...`** (`src/WhoCarried/Game/Tracker.cs`)

  Just before block, with the hit's final damage. Hits on enemies: remember Vulnerable-style boosts for after the hit; if the attacking player is Weak, count the damage they lost. Enemy hits on players or pets: credit the HP that Weak and Strength loss on the enemy kept off, and count the extra HP a Vulnerable-style debuff on the victim cost them. These can arrive as 0 (the game floors damage at zero), when Strength loss may be what took the whole attack away.

- **`private static void CreditKeptOff(Creature target, Creature blocker, decimal amount, decimal? baseDamage, V...`** (`src/WhoCarried/Game/Tracker.cs`)

  The HP that Weak-style debuffs and Strength loss on the attacker, and teammates' protection on the victim, kept off an enemy hit, each kind its even share worked out over the turn (`TurnKeptOff{TKey}`). Every enemy hit goes in, whatever it carries, since it uses up block and HP in every version. A kind's share is split between whoever applied it on this hit; a negative share takes back what was credited earlier this turn.

- **`if (sizes[m] != null || baseDamage is not decimal start) continue;`** (`src/WhoCarried/Game/Tracker.cs`) · also a comment in the code

  Arithmetic can't undo a hit taken to 0 or a ×0 buff: the game works it out again from where it started.

- **`Fight fight = Fight.Now;`** (`src/WhoCarried/Game/Tracker.cs`)

  A kind can earn a share on a hit that doesn't carry it (an earlier hit left less block in the version without it). Such a share goes to whoever applied the kind on the last hit this turn that carried it.

- **`int[] weakShares = Signed(kept.Weak, n => DebuffBonus.SplitIndexed(n,`** (`src/WhoCarried/Game/Tracker.cs`)

  Weak-style debuffs: shared by how much each shrank the hit, then between the owners of each one's parts.

- **`IReadOnlyList<(ulong Player, SourceRef Debuff, decimal Strength)> strengthParts = strengthSplit.Parts;`** (`src/WhoCarried/Game/Tracker.cs`)

  Strength loss: shared by how much Strength each took; exact ties take turns (per enemy that lost it).

- **`bool anyZero = protectionSplit.Any(p => p.Multiplier <= 0m);`** (`src/WhoCarried/Game/Tracker.cs`)

  Teammates' protection: by how much each shrank the hit, or evenly between the ×0 ones.

- **`if (PotionUse.Owner == null && EffectSources.Running is PowerModel buff && buff.Owner == creature &&`** (`src/WhoCarried/Game/Tracker.cs`)

  A buff on them healing at a turn's edge (Regen): shared by who put its stacks on, a later teammate's included.

- **`private static int CreditDebuffBonus(DebuffBonusTracker.PendingHit hit, DamageFacts facts, ulong? hitter)`** (`src/WhoCarried/Game/Tracker.cs`)

  The extra HP debuff multipliers (Vulnerable, Flanking) added to this hit: shared between the debuffs by how much each multiplied, then each debuff's part between the players whose stacks of it are still on the enemy. The hitter's own share is dropped: it's already in their damage. Returns the HP the debuffs claimed, shares the hitter dropped included, so a Strength bonus on the same hit can be held to what's left.

- **`private static void NoteGiftedHit(Creature target, decimal amount, ValueProp props, Creature? dealer, CardM...`** (`src/WhoCarried/Game/Tracker.cs`)

  A player's attack on an enemy about to land: if teammates gave them Strength, it waits for its result in `Fight.GiftedHits`. Any earlier one for the same enemy is dropped, so a hit that never landed can't lend its gifts to the next.

- **`decimal multiplier = DebuffBonusTracker.DamageMultiplier(_run, target, dealer, props, cardSource);`** (`src/WhoCarried/Game/Tracker.cs`) · also a comment in the code

  The card's enchantment (Instinct x2) multiplies the damage before Strength is added, so it isn't Strength's.

- **`private static void CreditStrengthGift(GiftedHit hit, DebuffBonusTracker.PendingHit? boosted, int debuffCla...`** (`src/WhoCarried/Game/Tracker.cs`)

  The extra HP Strength teammates gave the hitter added to this hit, shared by giver. The debuffs whose own bonus is credited (Vulnerable) are left out of Strength's multiplier, and Strength gets no more than what's left of the two's joint gain once theirs is taken, so the two never claim the same HP, past block included. A gift the hitter somehow gave themselves is dropped: it's already in their damage.

- **`private static void TrackStrengthLoss(PowerModel power, decimal amount, Creature? applier)`** (`src/WhoCarried/Game/Tracker.cs`)

  Keeps the lasting Strength players took off each enemy. Negative Strength from a player counts; a temporary Strength-down debuff (Piercing Wail) lowers Strength the same way but is counted as itself, so its own amount is taken back out. The order the two arrive in doesn't matter.

- **`private static IEnumerable<(PowerModel Power, ulong Player, int Share)> PartShares(DebuffBonusTracker.Ampli...`** (`src/WhoCarried/Game/Tracker.cs`)

  Shares `hp` a debuff did on one hit between the parts of its multiplier: each part with a power goes to that power's owners (Vulnerable's, Debilitate's), a part with none is the hitter's or victim's own and goes to nobody. With no parts, all of it is the debuff's.

