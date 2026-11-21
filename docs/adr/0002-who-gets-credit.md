# 2. Who gets credit for a hit or an effect

- Status: Accepted
- Date: 2026-11-21

## Context

The game rarely says outright which player is behind a piece of damage, a debuff stack, a kill or a gift. Pets, Poison and Doom piles, orbs, relics, effects firing at turn boundaries, other mods' content and potions thrown at teammates all reach the mod with different, partial facts.

## Decision

Credit follows a fixed precedence of the most direct facts the game gives (dealer, card, the model on the context stack, the effect seen running, then a fallback). When the facts run out or disagree, nobody gets the credit rather than a guess. Nothing names a mod: content is found through the game's own model list and base classes.

## Consequences

Unexplained hits show as Unknown or nobody's, and the log says so. The experimental effect-sources setting stays off by default, because it credits on weaker evidence.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class Attribution`** (`src/WhoCarried/Core/Attribution.cs`)

  Decides who gets credit for a hit on an enemy, and under which source. Source precedence: pet, then card, then the model on top of the choice-context stack, then the effect seen running (hits with no dealer), then the fallback (poison, or what fired on its own a moment ago). Player precedence: the dealer's player (pets resolve to their owner), then the chosen source's owner.

- **`SourceCandidate? trigger = facts.Card ?? facts.StackTop;`** (`src/WhoCarried/Core/Attribution.cs`)

  A pet's hit is listed under the pet, split by what made it attack: "Osty via Unleash".

- **`SourceCandidate? chosen = facts.Card ?? facts.StackTop ?? facts.Effect ?? facts.Fallback;`** (`src/WhoCarried/Core/Attribution.cs`)

  What was seen running beats the fallback's guess (a debuff the target happens to have).

- **`public static bool Counts(DamageFacts facts) => !(facts.TargetIsEnemy && facts.TargetHpInfinite);`** (`src/WhoCarried/Core/Attribution.cs`)

  A hit on an enemy whose health bar shows infinite counts for nothing on the attacking side.

- **`public static bool IsPileTick(DamageFacts facts, bool hasDealer, bool? effectIsPile)`** (`src/WhoCarried/Core/Attribution.cs`)

  Whether a hit on a Poison-style pile's holder can be that pile's tick: nothing explains it (no dealer, no card, nothing on the stack), and no other effect was seen running when its damage started. 
  - `effectIsPile`: Whether the effect seen running was the pile itself; null when none was seen.

- **`public static ulong? ResolveApplier(ulong? applierPlayerId, bool applierIsNonPlayer, SourceCandidate? card,`** (`src/WhoCarried/Core/Attribution.cs`)

  Who put a debuff on an enemy. A player applier wins (pets already resolve to their owner). An applier that isn't a player (an enemy) means no player gets it. With no applier at all, the card's owner, then the owner of whatever started the action.

- **`public static SourceCandidate? LegacySource(SourceRef? caller, SourceCandidate? effect, SourceCandidate? card)`** (`src/WhoCarried/Core/BlockStrip.cs`)

  Older games name no remover: only credit a live source that matches the content making the call. A known ownerless effect stays ownerless; the current player's card is never a guess for an enemy's call.

- **`public static class CardCreationCredit`** (`src/WhoCarried/Core/CardCreationCredit.cs`)

  Direct gifts name their contributor; a reaction can name a recipient as creator instead.

- **`public static IReadOnlyDictionary<ulong, int>? ForKill(Kill kill, Func<int, IReadOnlyDictionary<ulong, int>...`** (`src/WhoCarried/Core/EffectCredit.cs`)

  Who a kill's HP goes to. Null when it isn't counted: no effect acting, a player or pet, a creature already dead or at 0, one showing infinite HP, or Doom's own kill. Otherwise the enemy's own copy of the effect shares it out by who stacked it; with no copy, the effect's player gets it all. Empty when no player is behind it: an own copy no player stacked (an enemy's Fading ending it) credits nobody, not the effect's player. 
  - `ownCopy`: Splits HP by who stacked the enemy's own copy of the effect; null when it carries none. Only called for a kill that counts.

- **`public static IReadOnlyDictionary<ulong, int>? ForHandedOn(NewStacks stacks, int amount, Func<int, IReadOnl...`** (`src/WhoCarried/Core/EffectCredit.cs`)

  Stacks another debuff on the same enemy hands on as it acts (Hallowed turning half of itself into Doom, naming the enemy as the applier), shared by that debuff's owners. Null for any other stacks, and when no player owns the debuff: then they stay nobody's. 
  - `owners`: Splits an amount by who owns the acting debuff. Only called for stacks it handed on.

- **`public sealed class EffectScopes`** (`src/WhoCarried/Core/EffectScopes.cs`)

  Which piece of game content is running, carried through its asynchronous work, so that damage it deals with no dealer and no card (a modded power ticking at the start of a turn), or a creature it kills outright (a mod's Doom), can still be credited to it. The game layer enters an effect as a model's hook is called and leaves it as the hook returns its Task; the damage and kill commands enter an operation, which pins the effect running when it started. An effect is any object (the live power or relic instance); nothing here knows the game. Rules: a frame counts only while its hook is still running or the Task it returned is unfinished, and only in the fight it started in. When the innermost frame no longer counts there is no effect: looking past it to an outer one would credit a finished child's leftover work to its parent.

- **`public static bool IsTurnBoundaryHook(string name) => TurnBoundaries.Any(part => name.Contains(part, String...`** (`src/WhoCarried/Core/EffectScopes.cs`)

  The hooks worth watching: the edges of a turn, where effects fire on their own with no card or dealer. Turn starts and ends (orbs' too), and the steps a player's turn sets up with (energy reset, block cleared, before the hand draw) or a fight starts with.

- **`public Frame EnterKill(out object? effect)`** (`src/WhoCarried/Core/EffectScopes.cs`)

  A direct kill starting (no damage: the creature's HP just goes). `effect` is what it counts for: the effect running here, or null if none is, or if this kill happens inside another one (minions dying with their leader), which a card's kill wouldn't credit either.

- **`private static void Leave(AsyncLocal<Frame?> scope, Frame? frame, Task? returned)`** (`src/WhoCarried/Core/EffectScopes.cs`)

  Back to the caller's frame straight away: work the hook left pending already carries its own frame, and keeps it only as long as the returned Task runs.

- **`[JsonPropertyName("experimentalEffectSources")]`** (`src/WhoCarried/Core/Settings.cs`)

  Credits damage that arrives with no dealer and no card (a modded power ticking at the start of a turn) to the effect that was running when it started. Experimental, so off unless set by hand; read at start-up.

- **`public static class SupportCredit`** (`src/WhoCarried/Core/SupportCredit.cs`)

  Who gets the credit for help the game hands over without always naming a giver (energy, draws, block from no card). The most direct answer wins; when the game's answers disagree or run out, nobody does, rather than a guess.

- **`PowerModel power => FactsExtractor.PlayerIdOf(power.Applier),`** (`src/WhoCarried/Game/CardCreationSources.cs`)

  A recipient is not proof of who supplied a buff.

- **`internal static class EffectSources`** (`src/WhoCarried/Game/EffectSources.cs`)

  Which piece of content is running when something happens that nothing else names. This watches the game's turn-boundary hooks (`EffectScopes.IsTurnBoundaryHook`): turn starts and ends, the energy reset, block clearing and before-hand-draw steps of a player's turn, the start of a fight, and orbs' own turn-start and turn-end triggers. As a piece of content's hook runs, the live instance is the running effect (`EffectScopes`). Nothing names a mod: the hooks are found through the game's own model list and base classes. Installed once, when the first run starts, so every mod's content is registered by then. <list type="bullet`: 
- Always: the kill command pins the effect that started it, so a creature killed outright at the end of a turn (Zone the Spire's Hallowed, a mod's Doom) is credited to what judged it (`Tracker.OnDirectKill`). 
- Always: a debuff turning part of itself into another as it acts (Hallowed into Doom) hands its owners the new stacks (`Running`, read by `Tracker.OnPowerChanged`). 
- Experimental, off unless settings.json has "experimentalEffectSources": true: each damage command pins it too, so damage with no dealer, no card and nothing on the action stack (a modded power ticking at the start of a turn) has something to credit.

- **`Fallback: dealer == null ? PoisonFallback(target) : dealer.Player != null ? SelfFire.Recent(dealer.Player.N...`** (`src/WhoCarried/Game/FactsExtractor.cs`)

  Only used when there's no card and nothing on the stack: poison ticks, and things firing on their own.

- **`Effect: dealer == null && effect != null ? Safe(() => Candidate(effect)) : null,`** (`src/WhoCarried/Game/FactsExtractor.cs`)

  A dealer already says whose hit it is; what was running only fills in for hits without one.

- **`public static PoisonPower? PoisonTick(DamageFacts facts, Creature? dealer, Creature target, AbstractModel? ...`** (`src/WhoCarried/Game/FactsExtractor.cs`)

  The Poison pile a hit came from: no dealer, no card and nothing on the stack (so the fallback credited Poison), the target has Poison, and nothing else was seen running (Burn ticking on a poisoned enemy isn't Poison). Null for any other hit.

- **`[HarmonyPatch(typeof(DoomPower), nameof(DoomPower.DoomKill))]`** (`src/WhoCarried/Game/Patches.cs`)

  Doom kills never raise AfterDamageGiven: the creature's remaining HP goes with a direct kill.

- **`internal static class PotionUse`** (`src/WhoCarried/Game/PotionUse.cs`)

  The potion being used right now, in or out of combat, for as long as its effect runs: a potion thrown at a teammate names its owner as the giver of what it does. Any potion, a mod's included.

- **`internal static class SelfFire`** (`src/WhoCarried/Game/SelfFire.cs`)

  Things that fire on their own (the Defect's orbs at the end of the turn, and whatever a mod adds that works the same way) deal damage with no card and nothing on the action stack, so the hit arrives without a source. Every kind of damage goes through the game's damage command; when a player's hit starts with nothing to explain it, this looks at which piece of game content made the call, and remembers it for that hit. Nothing here names a mod: the content is found through the game's own model list, with its own name and picture.

- **`internal static class Models`** (`src/WhoCarried/Game/SelfFire.cs`)

  The game's list of every piece of content (cards, orbs, powers, and every mod's additions), by type and by id, for finding content's official copy and its picture without knowing about any mod in particular.

- **`private static void Support(ulong? giver, ulong recipient, SupportKind kind, int amount, string source)`** (`src/WhoCarried/Game/Tracker.cs`)

  Help one player gave another. A missing giver is logged, not guessed; gifts to yourself are dropped (see `RunStats.RecordSupport`).

- **`bool revive = creature.IsDead || creature.CurrentHp <= 0;`** (`src/WhoCarried/Game/Tracker.cs`)

  A revive (a death prevented or undone) is the dying player's own relic or potion, never a card that happens to be running. Most heals with no giver are a player's own (rest sites, relics), so they aren't logged.

- **`public static void OnBlockGained(Creature creature, decimal amount, CardModel? cardSource)`** (`src/WhoCarried/Game/Tracker.cs`)

  Block a player or their pet gained, after modifiers: a teammate's card that gave it names the giver (the card's real owner, so a card aimed at a teammate through a mod like Guard Allies still credits who played it).

- **`public static void OnDoomKill(IReadOnlyList<Creature> creatures)`** (`src/WhoCarried/Game/Tracker.cs`)

  Doom kills bypass the damage hooks: the game removes the creature's remaining HP with a direct kill. Count that HP as removed by the Doom power, shared by how much Doom each player added (or to whoever applied it, if that can't be worked out).

- **`public static void OnDirectKill(IReadOnlyCollection<Creature> creatures, AbstractModel? effect)`** (`src/WhoCarried/Game/Tracker.cs`)

  Creatures about to be killed outright, while `effect`'s turn hook runs (Zone the Spire's Hallowed judging at the end of a turn). Like a Doom kill, the HP goes with no damage hooks, so it's counted as the effect's damage; `EffectCredit.ForKill` decides who gets it. The enemy's own copy of the effect is the one whose stacks share it out (each judged enemy has its own Hallowed).

- **`public static void OnPowerChanged(PlayerChoiceContext? context, PowerModel power, decimal amount, Creature?...`** (`src/WhoCarried/Game/Tracker.cs`)

  Debuff stacks landing on a creature, after Artifact and other modifiers. Only debuff-type powers with positive changes count: buffs, reductions and duration ticks are ignored. Strength-down cards (Piercing Wail, Dark Shackles) apply their own debuff, which is what gets counted, so the Strength they remove isn't counted twice.

- **`if (amount > 0 && power.Type == PowerType.Buff && FactsExtractor.PlayerIdOf(power.Owner) is ulong buffed &&`** (`src/WhoCarried/Game/Tracker.cs`)

  A buff one player put on another (Blaze, Fade, Coordinate): only a player applier counts, so self-buffs and relic buffs with no applier never reach the log.

- **`if (amount > 0 && power.Type == PowerType.Buff && FactsExtractor.PlayerIdOf(power.Owner) != null)`** (`src/WhoCarried/Game/Tracker.cs`)

  Every buff stack on a player, theirs or not, so a heal it makes (Regen) is shared by who put the stacks on.

- **`DebuffBonusTracker.AddStacks(power, parts);`** (`src/WhoCarried/Game/Tracker.cs`)

  Not counted as applied: its owners applied the debuff it came from, and that's counted already.

- **`DebuffBonusTracker.AddStacks(power, who, stacks);`** (`src/WhoCarried/Game/Tracker.cs`)

  Every stack goes in the queue, a player's or not, so they wear off in the order they went on.

- **`public static void OnLegacyBlockStripped(Creature target, decimal amount)`** (`src/WhoCarried/Game/Tracker.cs`)

  v0.107's command has no remover or context (v0.111 and later pass both, so this path only runs on v0.107). Match the nearest calling content to a live turn effect or card context; an unrelated enemy effect during a player's action must not borrow that player's credit.

- **`public static void OnHpSet(Creature creature, decimal amount)`** (`src/WhoCarried/Game/Tracker.cs`)

  An enemy's HP set lower without a hit (Fur Coat starting it at 1): HP cut, credited to the effect's player and kept apart from damage. The effect is the one running a watched hook; failing that, the game content up the call stack, if exactly one player holds a relic of that kind.

