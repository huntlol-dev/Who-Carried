# 6. One build across game versions and other mods

- Status: Accepted
- Date: 2026-11-21

## Context

The mod must run on the public branch and the beta at once, next to other mods that patch the same game code. Between versions the game renames members, renumbers enums, changes overloads, and disposes resources the mod holds.

## Decision

Differences are looked up once, by name and shape, never decided by version number (GameCompat, HpLossPhases, MemberWrite, FieldBehind). Harmony patches go on the declaring method. Cached game resources are checked for disposal and looked up again.

## Consequences

A game update shows as a missing form in the start-up log instead of a crash. Older forms can go once the public branch catches up (tracked in [#11](https://github.com/huntlol-dev/Who-Carried/issues/11)).

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class FieldBehind`** (`src/WhoCarried/Core/FieldBehind.cs`)

  Reads a property's value straight from the private field behind it, so a patch another mod puts on the getter doesn't change the answer. Guard Allies makes CardModel.Owner name the teammate a card is aimed at while it plays; the field still holds the player who played and paid for it. Falls back to the property when this game version has no such field (or one of another type), so a rename costs only the patched case.

- **`public static class HookPatching`** (`src/WhoCarried/Core/HookPatching.cs`)

  Which of content's hooks can be watched with a Harmony patch without changing what they do. A hook declared in a generic class (a mod's shared base, like one rune class per Form card built on `FormRune<TCard>`) runs as one piece of machine code for every version of that class. Harmony builds its replacement for the one version it's handed and points the shared code at it, so every version then runs as that one: each Form rune looks for the same Form card, and all but one quietly do nothing. Those hooks are left unwatched; their effects just go uncredited.

- **`public static class HpLossPhases`** (`src/WhoCarried/Core/HpLossPhases.cs`) · also a comment in the code

  The game's HP-loss phases are flags. Real damage settles one phase at a time; a preview names several at once. The numbers aren't fixed: v0.111 has BeforeOsty = 1 and AfterOsty = 2, while v0.113 adds BeforeWuppy = 1 and moves them to 2 and 4. An enum value is compiled into this DLL, so compare the shape (exactly one flag), never a number.

- **`public static class MemberWrite`** (`src/WhoCarried/Core/MemberWrite.cs`)

  Sets a property by name, even one the game has since made get-only: an auto property without a setter still has its compiler-made backing field. Pass the object boxed if it's a struct, and read the result from the same box.

- **`public sealed class RunOrigin`** (`src/WhoCarried/Core/RunOrigin.cs`)

  Whether the run starting now was loaded from a save, going by which of the game's set-up calls ran. The save's reload count can't tell on its own: on v0.107 only the host bumped it, so on a co-op run's first reload a guest's count was still 0. From v0.111 every player bumps it (checked against the decompiled games on 2026-11-21), so on today's branches the count alone would do; the set-up calls remain the first check.

- **`MethodInfo declared = hook.DeclaringType!.GetMethods(Instance | BindingFlags.DeclaredOnly)`** (`src/WhoCarried/Game/CardCreationSources.cs`) · also a comment in the code

  Harmony must receive the declaring class's MethodInfo, not an inherited reflection wrapper.

- **`if (IsSharedPile(power)) Piles.GetOrCreateValue(power).Add(player, stacks, power.Amount);`** (`src/WhoCarried/Game/DebuffBonusTracker.cs`) · also a comment in the code

  The game has already added them: Hook.AfterPowerAmountChanged fires after the amount changes.

- **`MethodInfo? kill = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Kill),`** (`src/WhoCarried/Game/EffectSources.cs`) · also a comment in the code

  The overload every other one hands its creatures to: v0.113 added a card source, and the old form now just passes null on, so one-creature and damage kills skip it there.

- **`private static MethodInfo Declared(MethodInfo method)`** (`src/WhoCarried/Game/EffectSources.cs`) · also a comment in the code

  Harmony won't patch an inherited method reflected through a subclass: go back to where it's declared.

- **`public static SourceCandidate? StackTop(PlayerChoiceContext? context)`** (`src/WhoCarried/Game/FactsExtractor.cs`) · also a comment in the code

  The model that started this damage: the top of the context's model stack (LastInvolvedModel on every game version). Some effects (things that fire when you're hit) run in a hook context that names its model without pushing it, so fall back to that.

- **`internal static class GameCompat`** (`src/WhoCarried/Game/GameCompat.cs`)

  The few game APIs that differ between game versions (written for v0.107 and v0.111; today the public v0.111 and the beta v0.113), looked up once by name so one build runs on both. Each picks whichever form this game has; nothing here decides by version number.
- Checked against the decompiled games on 2026-11-21: the damage maths (a CardPlay parameter on ModifyDamageMultiplicative and Hook.ModifyDamage), the input names (accept renamed confirm, right-stick altUp/altDown) and the public ModelStack all arrived in v0.111. They differ only from v0.107, so on the two branches supported today (v0.111 and v0.113) these lookups always find the newer form. What really differs between v0.111 and v0.113: RunManager.OnEnded's return type (`RunFrom`), the HP-loss phase numbers (`HpLossPhases`), a CreatureCmd.Kill overload with a card source (EffectSources), and HoverTip.Id losing its setter (`MemberWrite`).
- The context's model stack: both keep it in the same private field, and its top is LastInvolvedModel.
- Card effects in progress: CombatManager.IsExecutingCardOrPotionEffect, looked up by name; without it the running action's owner is used.
- Card owner: read from CardModel's private _owner field (see `CardOwner`); the Owner property if a version renames it.

- **`public static SerializableRun? RunFrom(object? result)`** (`src/WhoCarried/Game/GameCompat.cs`)

  The saved run from RunManager.OnEnded's result: the run itself up to v0.111, a PostRunProgressUpdateResult holding it in `run` from v0.113. Null if there's none (a second end returns an empty result).

- **`public static Player? CardOwner(CardModel card) => CardOwnerRead(card);`** (`src/WhoCarried/Game/GameCompat.cs`)

  The player who owns a card, read from the game's own field so another mod's patch on the Owner getter can't change it (Guard Allies names the teammate a card is aimed at while it plays; the field keeps who played and paid). Identical to `CardModel.Owner` in the game itself. Credit for what a card did reads this; who received something (the card drawn, the card made) still reads Owner.

- **`private static bool Cached(Dictionary<string, Texture2D?> cache, string key, out Texture2D? texture)`** (`src/WhoCarried/Game/GameReader.cs`) · also a comment in the code

  A cached picture that can still be used. The game disposes pictures it unloads (after a fight, on the way to the menu), which kills our cached handle to the same picture; a dead one is looked up again. A cached "none" stays none.

- **`private static string PlayerName(Player p, int index, int playerCount)`** (`src/WhoCarried/Game/GameReader.cs`) · also a comment in the code

  Solo runs use the "None" platform, whose player id is just 1, so ask Steam for the local persona instead. Raw (unescaped) names: our labels are plain text, not BBCode.

- **`/// <summary>Hook.AfterDamageGiven fires for every damage result, including killing blows.</summary>`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  Parameter names must match the game's method parameters exactly (Harmony binds by name).

- **`AfterDamageGivenPatch` and `BeforeDamageReceivedPatch`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  Harmony's `AffectsOriginal` guard treats a `void Prefix` with a reference-type, `ref`, or `out` parameter as able to affect the original method. Harmony's own `__instance`, `__originalMethod`, and `__state` don't count. Harmony skips such a prefix once an earlier one has returned `false`, but it still runs every postfix.

  Each `Prefix` stays at default priority, sets `__state` to `true`, and calls `Observe`, so an unsuppressed hit is still recorded before the game's listeners run. To record each hit once, the `Postfix` calls `Observe` only when `__state` is still `false`. If an earlier prefix throws, Harmony skips both methods, and Who Carried misses the hit. Default priority also lets higher-priority prefixes that adjust the parameters run first.

- **`if (!HpLossPhases.IsSingle((int)phases)) return;`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  Real damage settles one phase at a time; a call naming several is a preview and never removes HP. Checked by shape, not by name: the phase numbers differ between game versions (see HpLossPhases).

- **`[HarmonyPatch(typeof(RunManager), nameof(RunManager.OnEnded))]`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  The run is over. OnEnded returns the saved run up to v0.111 and a result wrapping it from v0.113; Harmony refuses a __result typed as either on the other game, so take it as object (see `GameCompat.RunFrom`).

- **`[HarmonyPatch]`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  The game setting up a run loaded from a save: Continue, or joining a co-op run the host reloaded. A co-op guest takes this path too, even when its reload count is still 0 (v0.107 bumped it only for the host).

- **`[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.LoseBlock))]`** (`src/WhoCarried/Game/Patches.cs`) · also a comment in the code

  Block removed without a hit: v0.111 and later pass context and remover; v0.107 passed only two arguments, so the legacy path only runs on v0.107.

- **`Tracker.Note($"game {GameVersion()}: {applied}/{PatchClasses.Length} patches applied" +`** (`src/WhoCarried/ModEntry.cs`)

  In mod.log too, which players send: a game update that breaks a patch shows in the first log they share.

- **`try { EffectSources.InstallOnce(Tracker.DataDir); }`** (`src/WhoCarried/ModEntry.cs`) · also a comment in the code

  Once every mod's content is registered; after the run's log starts, so its summary lands in it.

- **`internal sealed class CardVisuals`** (`src/WhoCarried/UI/CardVisuals.cs`) · also a comment in the code

  Draws deck cards with the game's own pooled card node. Every card taken from the pool is tracked and handed back, with its mouse filter restored, by `ReleaseAll`, so the game's own screens never see a modified card.

- **`card.Position = CardSize * scale / 2;`** (`src/WhoCarried/UI/CardVisuals.cs`) · also a comment in the code

  The game's card node draws centred on its own origin (its grids place cards at cell centres), so put the origin at the slot's centre.

- **`Font? Caps() => RecapTheme.Tracked(true, k.F(1));`** (`src/WhoCarried/UI/Climb.cs`) · also a comment in the code

  Fonts and pictures are looked up at each draw: the game can dispose ones kept from earlier.

- **`if (GameArt.Get(GameArt.Dot) is Texture2D dot)`** (`src/WhoCarried/UI/Climb.cs`) · also a comment in the code

  Pictures are looked up at each draw: the game can dispose a handle kept from earlier.

- **`if (Cache.TryGetValue(name, out Texture2D? cached) && (cached == null || GodotObject.IsInstanceValid(cached...`** (`src/WhoCarried/UI/GameArt.cs`) · also a comment in the code

  The game disposes pictures it unloads, which kills our handle too: look a dead one up again.

- **`if (Stones.TryGetValue(palette, out ImageTexture? stone) && (stone == null || GodotObject.IsInstanceValid(s...`** (`src/WhoCarried/UI/HewnStone.cs`) · also a comment in the code

  The game disposes textures it unloads; a dead handle has to be redrawn like GameArt re-looks-up its own.

- **`public static Texture2D? Alive(Texture2D? texture) => texture != null && GodotObject.IsInstanceValid(textur...`** (`src/WhoCarried/UI/Kit.cs`) · also a comment in the code

  The picture, or null if the game has disposed it (it frees a fight's pictures when the fight ends).

- **`var keep = new TextureRect { Texture = texture, Visible = false, MouseFilter = Control.MouseFilterEnum.Igno...`** (`src/WhoCarried/UI/Kit.cs`) · also a comment in the code

  Held by a hidden picture node and read back at each draw: the game may dispose our handle to the texture after a fight, but the node keeps the picture itself alive and hands out a fresh handle.

- **`private static void Load()`** (`src/WhoCarried/UI/RecapTheme.cs`) · also a comment in the code

  Loads Kreon once, and again if the game has disposed it: the fonts are shared with the game, which disposes resources it unloads (after a fight), and a dead font would stop every label from being made.

- **`FontManager.ClearCache();`** (`src/WhoCarried/UI/RecapTheme.cs`) · also a comment in the code

  The game's cache may still hold a font released between scenes.

- **`Font? regular = RecapTheme.Regular, bold = RecapTheme.Bold;`** (`src/WhoCarried/UI/TimelineTab.cs`) · also a comment in the code

  Looked up at each draw: the game can dispose fonts kept from earlier.

- **`if (NHoverTipSet.CreateAndShow(owner, GameTip()) is NHoverTipSet set)`** (`src/WhoCarried/UI/TopBarButton.cs`) · also a comment in the code

  Null means the game is holding tips back right now; that's not a failure.

- **`private static IHoverTip GameTip()`** (`src/WhoCarried/UI/TopBarButton.cs`) · also a comment in the code

  The game's tips take their title from its own text tables, which don't have ours: start from one of its plain lines and put our words in. Id became get-only in game v0.113, so MemberWrite falls back to its backing field.

