# 8. Pure Core, game glue, and per-fight memory

- Status: Accepted
- Date: 2026-11-21

## Context

The mod's rules need unit tests, but the game and Godot can't be loaded in a test.

## Decision

Core has no game or Godot types: plain facts in, views out. Game/ is glue that reads the game into those facts, on the main thread. Memory for one fight lives in Fight, which is swapped for an empty one at each fight's start and end.

## Consequences

Core is covered by the test project; Game/ and UI/ are checked in the game. Nothing kept for one fight can reach the next.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class ColourMath`** (`src/WhoCarried/Core/ColourMath.cs`)

  Player colours as plain numbers: hex in and out, the recap's readability rule, HSL, and how different two colours look (CIE76 ΔE). No Godot types, so the rules built on it are unit-tested.

- **`public static class DebuffBonus`** (`src/WhoCarried/Core/DebuffBonus.cs`)

  What debuffs changed about a hit (extra damage from Vulnerable), and how to share it between the players who applied them. Pure arithmetic; the game layer supplies the numbers. Damage kept off is `TurnKeptOff{TKey}`'s.

- **`public static class RecapBuilder`** (`src/WhoCarried/Core/RecapBuilder.cs`)

  Turns counted stats into exactly what the panel and the exported card display. No game or Godot types.

- **`public sealed class Settings`** (`src/WhoCarried/Core/Settings.cs`)

  The mod's settings. The hotkey is a Godot Key enum name ("F8") or an empty string when unbound; it stays a string so Core remains independent of the game and engine assemblies.

- **`internal static class Tracker`** (`src/WhoCarried/Game/Tracker.cs`)

  Glue between game events and the pure core. All calls arrive on the game's main thread.

- **`public static class Loc`** (`src/WhoCarried/Localization/Loc.cs`)

  Small, game-independent formatting boundary. The game supplies lookup and culture.

- **`internal static class HotkeyBinding`** (`src/WhoCarried/UI/HotkeyBinding.cs`)

  The key that opens the recap. Core stores only its enum name so the setting remains engine-independent.

- **`internal sealed class Fight`** (`src/WhoCarried/Game/Fight.cs`)

  What the mod remembers about the fight in progress. `Reset` swaps in an empty one as a fight starts and as it ends, so nothing kept for one fight reaches the next and nothing has to be cleared by hand: memory a new rule keeps for a fight belongs here. Memory tied to one enemy or one power (a debuff's stacks) stays with that object instead, since every fight brings new ones.

