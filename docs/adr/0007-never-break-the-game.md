# 7. The mod never breaks the game

- Status: Accepted
- Date: 2026-11-21

## Context

The mod is client-side and cosmetic. A bug in it must never cost a player their run, their save or the game's own screens.

## Decision

Logging, file moves, run-info reads and UI builds never throw into the game. A failed part degrades to less (a plain box, a note in place of a view, counting in memory) and is logged.

## Consequences

Failures show in the logs, not on screen. Catch-alls that swallow errors without logging are tracked in [#3](https://github.com/huntlol-dev/Who-Carried/issues/3).

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class DataFolderMove`** (`src/WhoCarried/Core/DataFolderMove.cs`)

  Moves the mod's files out of the folder older versions kept them in (data/ beside the DLL). Where both folders have a file, the newer one wins; an older copy is left where it was rather than deleted. Never throws.

- **`public sealed class EventLog`** (`src/WhoCarried/Core/EventLog.cs`)

  Plain-text debug log, one line per event. Never throws on write.

- **(an empty catch block)** (`src/WhoCarried/Core/EventLog.cs`)

  keeping the old log is a nicety; the new one matters more

- **(an empty catch block)** (`src/WhoCarried/Core/EventLog.cs`)

  logging must never break the game

- **`catch (JsonException) { /* A malformed or newer event must not discard the rest of the run. */ }`** (`src/WhoCarried/Core/LogReplay.cs`)

  A malformed or newer event must not discard the rest of the run.

- **`private static Func<CardModel, Player?> FindCardOwner()`** (`src/WhoCarried/Game/GameCompat.cs`) · also a comment in the code

  Building the reader must never stop GameCompat loading: the plain getter is always a safe answer.

- **`Func<CombatManager, Player, bool> call;`** (`src/WhoCarried/Game/GameCompat.cs`) · also a comment in the code

  A changed signature leaves this game without the check (the running action's owner stands in), not throwing.

- **`public static RunInfo ReadRunInfo(IRunState run, string runKey, string modVersion)`** (`src/WhoCarried/Game/GameReader.cs`)

  What this run is being played with, for run.json. Every field is read on its own: whatever the game won't give (a branch without the call, a mod without a version) is "unknown", and this never throws.

- **`if (midEffect == null)`** (`src/WhoCarried/Game/SupportGiver.cs`) · also a comment in the code

  Only asked on a game without the card-effect check; a missing member there shouldn't lose the gift.

- **`LogError("making the run's folder", e); // counting carries on in memory`** (`src/WhoCarried/Game/Tracker.cs`)

  counting carries on in memory

- **`if (path == null) return; // no run folder: the recap still works from memory`** (`src/WhoCarried/Game/Tracker.cs`)

  no run folder: the recap still works from memory

- **`catch (FormatException) { /* A broken translation must not hide the panel. */ }`** (`src/WhoCarried/Localization/Loc.cs`)

  A broken translation must not hide the panel.

- **`internal static class GameArt`** (`src/WhoCarried/UI/GameArt.cs`)

  The game's own UI art the recap is dressed in: banners, energy gems, the top bar, map room icons, stats-screen icons, and power, intent and reward icons that give each award and heading a picture of its own. Loaded on first use and cached; a missing texture comes back as null and the recap draws without it. (Checked 2026-11-21: the ancient card frame entry, GameArt.Frame, is no longer used since the neon cards.)

- **`internal static class HotkeyRebind`** (`src/WhoCarried/UI/HotkeyRebind.cs`)

  The press-a-key prompt behind the recap's hotkey button. It owns its own GUI listener so it still works if controller support cannot attach to the panel.

- **`private static Control Safe(Kit k, int index, PadTab pad, Func<Control> build)`** (`src/WhoCarried/UI/RecapPanel.cs`)

  One view; if it fails to build, a note in its place so the rest of the recap still opens.

- **`private static bool _historyBroken;`** (`src/WhoCarried/UI/RecapUi.cs`)

  Set once opening the page has failed: "Run history" then does nothing for the rest of the session.

- **`private static void Recover()`** (`src/WhoCarried/UI/RecapUi.cs`)

  After something failed (perhaps with what was open already freed): the recap as it was before run history, the live run with no extra buttons; with no run loaded, the history page; if that's broken too, nothing, and key focus goes back to the game. Never throws, and can't loop: a failing page sets `_historyBroken` before it comes back here.

- **`private static void ShowOwnTip(Control owner)`** (`src/WhoCarried/UI/TopBarButton.cs`)

  Fallback when the game's tip can't be made: the same words in a small panel of our own.

