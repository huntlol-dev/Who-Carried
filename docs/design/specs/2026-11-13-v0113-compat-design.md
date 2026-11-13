# Slay the Spire 2 v0.113.0 (beta) compatibility

Date: 2026-11-13. Branch: `fix/sts2-update` (off `main` at `68ca8c2`, Release 1.4.0).

## Background

Mega Crit shipped **v0.113.0 to the `public-beta` branch on 2026-11-12** (game commit `16ac0fe3`): the Fool (new
character), the Blitz and Dread game modes, Wuppy and other event relics, and many fixes. The public branch is being
moved up to v0.111.0 at the same time. The patch notes have no modding section, but the game's API changed.

Method: decompiled `sts2.dll` for v0.111.0 and v0.113.0 (`E:\Claude\sts2-decompiled-v0.111.0`, `-v0.113.0`; reference
DLLs saved to `E:\Claude\sts2-refs\v0.113.0`), diffed every type the mod touches, and checked Harmony 2.4.2's source for
how it handles each change.

**The mod still compiles against v0.113 with no errors or warnings, and all 388 Core tests pass.** Every break is
at runtime, where the compiler can't see it.

## What broke

### B1. The run-end patch no longer applies (high)

`RunManager.OnEnded(bool)` used to return `SerializableRun`. It now returns `PostRunProgressUpdateResult`, a record
struct holding the run in a public field `run` (plus `success`, `isSingleplayer` and the ascension change).
`RunEndedPatch.Postfix` asks for `SerializableRun __result`. Harmony checks this when patching
(`MethodCreatorTools`: "Cannot assign method return type ... to __result type ..."), and throws. `ModEntry` catches
it, so the game doesn't crash: the mod logs `patch RunEndedPatch failed` and loads with **24/25 patches** (the earlier count of 22 was wrong; `ModEntry` lists 25).

What players see on v0.113:
- The recap still opens on the game-over screen (that's a separate patch), but `Tracker.OnRunEnded` never runs.
- The run is never marked finished, and it shows as neither a victory nor a defeat.
- No badges are recorded.
- On a win, the last fight's lowest-HP moments aren't committed.
- The saved `stats.dat` (and `summary.json` on the run-history branch) describes an unfinished run.

### B2. HP-loss phase values moved, so the live DLL checks the wrong phases (medium)

`HpLossHookPhase` used to be `BeforeOsty = 1, AfterOsty = 2, All = 3`. It's now
`BeforeWuppy = 1, BeforeOsty = 2, AfterOsty = 4, All = 6`. C# bakes enum values into the calling DLL, so the
released 1.4.0 build's `ModifyHpLostPatch` filter (`phases != BeforeOsty && phases != AfterOsty`) now compares
against 1 and 2. On v0.113 that means:
- It measures the new BeforeWuppy phase and BeforeOsty.
- It **drops AfterOsty**. Anything an armour layer eats from what's left of a hit after Osty takes it isn't
  counted.

Rebuilding against v0.113 fixes the numbers for the beta but breaks them on v0.111 in the other direction. One DLL has
to work on both branches.

### B3. Nothing else fails to bind

Every other patched method was checked: `Hook.*`, `CreatureCmd.Heal/LoseBlock/SetCurrentHp/Damage`,
`PlayerCombatState.GainEnergy` (`_player` still exists), `DoomPower.DoomKill`, `RunManager.SetUp*`,
`NGameOverScreen._Ready`, `NTopBar.Initialize/UpdateNavigation`, and `PotionModel.OnUseWrapper`. The reflection
names (`ModelDb._contentById`, run-history JSON keys) also still exist.
- `Hook.AfterDeath` gained `CardModel? source` (before `wasRemovalPrevented`). Harmony binds by name, so the patch
  still binds.
- `CreatureCmd.Damage` gained an overload taking `IEnumerable<DamageTargetData>`. `DamageCommandPatch` patches every
  overload by name and already sees nested calls, so this is one more link in the same chain.
- `NTopBar.UpdateNavigation` went from private to public. The string target still resolves.

## Gameplay changes that affect the numbers (not breaks)

### G1. Wuppy: a pet that soaks hits before block

The Wuppy event relic (Underdocks event "Wuppy in Trouble") adds a pet that keeps its HP between fights. The new
`Hook.ModifyPreBlockDamageTarget` sends part of a hit to the pet **before block** (Osty soaks after block). The hit
then reports an extra `DamageResult` for Wuppy, and runs `ModifyHpLost` with the new `BeforeWuppy` phase.
`DamageResult` also gained `IntendedHpLoss` and `OriginalTarget`.
- This needs checking: Wuppy's soaked HP should count like Osty's (`PetTanked`, and Guardian if we decide so). Block
  shouldn't be double-counted when the hit is split.

### G2. The Fool's arrows

Arrow attacks use the normal `AttackCommand` with the Fool as the dealer, plus a new `ValueProp.FromArrow` flag
(`0x20`). The mod doesn't compare `ValueProp` values directly, so this should credit as normal card damage.
`ImpaledPower` is per-applier and only counts hits. Arrows dislodged on death pass the killing card as `source`.
- This needs checking: arrow hits and dislodges should show under the right card in Sources and Decks.

### G3. Follow-up hits with `ModifyDamageHookType.Cap`

Omnislice's second hit and Rain Shot's follow-ups now pass `ModifyDamageHookType.Cap` through `CreatureCmd.Damage`.
`ModifyDamagePatch` only records `All`, so Vulnerable and Weak bonus maths skips these hits. That's probably right,
since the follow-up copies an already-modified number, but check that it doesn't leave a stale pending hit.

### G4. Blitz and Dread modes

- **Blitz** has no map and makes gold meaningless. The recap's header and facts, the gold per player, and
  `RunHistory`'s `map_point_history` reading should cope with an empty or odd map history.
- **Dread** stacks curses. Nothing in the mod depends on it, so a quick look is enough.

### G5. The Fool as a character

The mod has no hard-coded character list (colours come from the game, and shades handle duplicates). The Fool's card
colour and name should just work. Check them on the recap.

## Goals

1. One DLL works on **v0.111 (public) and v0.113 (beta)**, with every patch applying on both. This matches the mod's
   existing two-branch pattern (`LoseBlockPatch`).
2. Runs end properly on v0.113, with a victory or defeat, badges, and a finished `stats.dat`.
3. Absorb-layer measuring checks the right phases on both branches.
4. Wuppy and the Fool get correct credit, or at least nothing wrong.
5. Ship as **1.4.1** (a fix).

Not in scope: new stats for Fool mechanics (arrows impaled, Aim), Blitz- or Dread-specific stats, and dropping v0.107
support (min_game_version stays as it is unless 0.107 code is in the way).

## Design

### D1. Run end reads either return type

`RunEndedPatch.Postfix(bool isVictory, object __result)`. Harmony boxes the struct for `object`, and `object` accepts
both versions.
- A new helper `GameCompat.RunFrom(object? result)` returns `SerializableRun?`:
  - a `SerializableRun` as is;
  - otherwise the value of a public field or property named `run` on the result's type;
  - `null` if there's nothing (`OnEnded` called twice returns `default`, with `run` null; `RecordBadges` already
    handles null).
- Cache the `FieldInfo` per type.

### D2. HP-loss phases matched on the live enum, not baked-in numbers

A real HP-loss call names exactly one phase, and a preview names several (`All`). Replace the two-value comparison
with "exactly one flag set": `int p = (int)phases; p != 0 && (p & (p - 1)) == 0`. This works on both numberings and
takes in BeforeWuppy, so a layer that eats part of the hit sent to Wuppy is measured like the others. Comment why
the rule is numeric.
- Audit for other baked-in game enum values the mod compares. Only `HpLossHookPhase` and `ValueProp` changed between
  versions, and `ValueProp` only added a flag, but grep for `== ValueProp.`, `HasFlag`, and casts.

### D3. A patch-health line players can report

`ModEntry` already logs `N/M patches applied`. Also log each failed patch's name and the game version
(`release_info.json`, or the game's version API) in one line to `mod.log`. Then the next API change shows up in the
first log a player sends. No UI.

### D4. Wuppy credit (after the in-game check)

If G1's check shows Wuppy's soaked HP is missing or wrong, treat Wuppy like Osty:
- HP it loses to enemies counts as its owner's `PetTanked`.
- The pre-block split mustn't count the soaked part as block.

Use `DamageResult.OriginalTarget` when present (via reflection, because v0.111 doesn't have it). If the check shows
it already works, change nothing.

## Testing

- Core unit tests stay green (`dotnet run --project tests/WhoCarried.Tests -c Release`).
- New unit test for the phase rule (D2), with the old and new numberings as plain ints. The rule lives in `Core` as
  `HpLossPhases.IsSingle(int)`, so it's testable without the game.
- `GameCompat.RunFrom` can't be unit-tested without game types, so check it in the game.
- Build against **both** reference sets: `-p:GameData=E:\Claude\sts2-refs\v0.111.0` and the installed v0.113.
- **In-game, last, with the owner's go-ahead.** v0.113 beta, other mods turned off, a testing profile (1 or 2), not
  the owner's Profile 3:
  1. `mod.log` shows 25/25 patches.
  2. A short singleplayer run as the Fool. Use the console to reach a fight, shoot arrows, die or win. The recap
     shows a finished run with the right result and badges, and arrow damage under the right cards.
  3. If it's reachable with the console: get the Wuppy relic, take a hit, and check Defense and `PetTanked`.
  4. Start a Blitz run, end it quickly, and check that the recap and run folder are fine.
  - v0.111 regression: switch the Steam branch only if the owner agrees. Otherwise rely on the v0.111 build plus
    the reasoning in D1 and D2.

## Release

1.4.1: `WhoCarried.json` version, CHANGELOG, a short friendly Workshop note ("works with the v0.113 beta: runs end
properly again"), following `docs/releasing.md` and the gallery-vanishing precautions.

## Decisions (owner, 2026-11-13)

1. Nothing was seen to break; the owner assumed the update broke the mod. The diff confirmed it does (B1, B2, B4).
2. One DLL for v0.111 and v0.113: yes.
3. Ship 1.4.1 before run history, then rebase run history onto it: yes.
4. Count Wuppy as a pet, like Osty: yes.

## Found while building

### B4. The kill-command watch missed most kills on v0.113

`EffectSources` watches `CreatureCmd.Kill(IReadOnlyCollection<Creature>, bool)` as the overload every kill passes
through. v0.113 added `Kill(..., CardModel? cardSource, bool)` overloads and made the new collection form the one
every kill ends up in. The old form just passes `null` on, so one-creature kills and damage kills skip it. Direct-kill
credit (a mod's Doom, Zone the Spire's Hallowed) would have been lost.
- Fix: watch the new form when it exists, and the old one otherwise.

### Wuppy already counts like Osty

Each result of a hit is reported through `Hook.AfterDamageGiven` with that result's receiver as the target. Wuppy is
added by `PlayerCmd.AddPet`, so it has a `PetOwner`. Its pre-block share therefore takes the existing pet path in
`Tracker.OnDamage` and lands in its owner's `PetTanked`. D4 needs no code change, only the in-game check.
- A known leftover, shared with Osty: Weak's "prevented" maths uses the owner's block and HP and ignores what the
  pet would soak.

### Checked and fine

- Every `GameCompat` lookup still resolves on v0.113.
- `CardCreationSources`' base hook is unchanged.
- Dislodging an arrow deals no damage. It only gives energy or block (Yah, Twine, Epic Retrieval).

### Patch check without the game

A scratch harness (the same approach as `tools/spikes/CardCreationAttribution`) applies all of `ModEntry`'s patch
classes with Harmony against the real game DLLs:
- v0.113, unfixed `main`: **24/25**, with `RunEndedPatch` failing: "Cannot assign method return type
  PostRunProgressUpdateResult to __result type SerializableRun".
- v0.113, this branch: 25/25. The kill watch picks `Kill(collection, CardModel, bool)`. `RunFrom` handles a
  `SerializableRun`, null, an empty result and a filled result.
- v0.111, this branch: 25/25. The kill watch picks `Kill(collection, bool)`, and `RunFrom` passes the run straight
  through.

## In-game check (2026-11-13, v0.113.0 beta, only Who Carried enabled, test Profile 1)

- `mod.log`: `game v0.113.0: 25/25 patches applied`. Every `GameCompat` API resolved. The kill command was watched.
- **Fool arrows** (Ironclad given Quick Shot, which grants an arrow slot): `You <- Card:QUICK_SHOT (Quick Shot) 10 hp`.
  The recap's top source and card of the run is Quick Shot.
- **Wuppy** (`relic WUPPY`): it took both slime hits before block (60 → 53 HP, the Ironclad untouched). The log shows
  `You pet WUPPY took 4 hp` and `3 hp`. Defense shows "7 tanked by pets", and `stats.dat` has `PetTanked: 7`.
- **Run end** (a console death in the second fight): `run ended: defeat`. The recap header says Defeat, and
  `stats.dat` has `Finished: true`, `Victory: false`, `Badges: []` (none earned on floor 3).
- Not tested: Blitz is locked on the test profile ("play a single Ascension run"), and `unlock` changes the real
  profile. A victory with badges wasn't played either; `RunFrom` with a filled result was covered by the harness.
- **The Fool itself** (unlocked on test Profile 1 only, with `unlock epochs FOOL1_EPOCH`): one fight playing Foolish Shot
  (21, with the Song Bow's 6 Aim) and two Strikes (5 and 6), then a console death. The recap shows the Fool's portrait
  and yellow colour, Foolish Shot as card of the run (66%), the right numbers in Sources (21 and 11), and the Fool's
  card art in Decks. The arrow returned to the bow when the slime it hit died.
