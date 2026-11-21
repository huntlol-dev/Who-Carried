# 16. Dev preview and replay

- Status: Accepted
- Date: 2026-11-21

## Context

Visual checks need screenshots of every view without playing a run, and replays rebuild a recorded run with today's rules.

## Decision

preview.flag and replay.flag in the data folder drive the real recap with sample or recorded data, screenshot it and close the game. Sample data uses separate random streams, so adding a stat doesn't change the other numbers.

## Consequences

The preview ignores the real, idle cursor and drives hover directly.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`if (options.Skip(1).Select(WindowSize).FirstOrDefault(s => s != null) is Vector2I size)`** (`src/WhoCarried/UI/DevPreview.cs`)

  "history eng 2560x1080": the page in a borderless window of that size, scaled the way the game's "Auto" aspect setting would (NGlobalUi.OnWindowChange). Nothing is saved: the game writes its window size only when it quits normally, and the preview run is killed.

- **`Later.Run(0.75, () => TimelineTab.PreviewShowFight?.Invoke(sample.View.FightPoints.Count * 2 / 3));`** (`src/WhoCarried/UI/DevPreview.cs`)

  The idle real cursor can take hover back a frame later; open the readout directly for the screenshot.

- **`Later.Run(1.0, ()`** (`src/WhoCarried/UI/DevPreview.cs`)

  Injected presses are handled on the next frame, so each step reports the previous one's result.

- **`Later.Run(2, ()`** (`src/WhoCarried/UI/DevPreview.cs`)

  Two shots: the message while it is up, and the bar once it has reverted. The message clears after four seconds, so a single shot at six only ever caught the empty bar — and the message's own placement, clear of Close, is the thing worth looking at.

- **`var help = new Random(11); // its own stream, so the other sample numbers don't change`** (`src/WhoCarried/UI/DevPreview.cs`)

  its own stream, so the other sample numbers don't change

- **`var given = new Random(13); // 1.4.0's kinds of help: their own stream, so the older ones keep their numbers`** (`src/WhoCarried/UI/DevPreview.cs`)

  1.4.0's kinds of help: their own stream, so the older ones keep their numbers

- **`var gifted = new Random(17); // Strength given: its own stream too, so nothing above changes`** (`src/WhoCarried/UI/DevPreview.cs`)

  Strength given: its own stream too, so nothing above changes

- **`var purse = new Random(13);`** (`src/WhoCarried/UI/DevPreview.cs`)

  Gold has its own random stream, so the other sample numbers don't change.

- **`internal static class Replay`** (`src/WhoCarried/UI/Replay.cs`)

  Rebuilds the recap of a recorded run with today's rules, if replay.flag exists in the mod's data folder (`Tracker.DataDir`): the run played most recently, or the run whose folder name (in runs\) the flag holds. Decks, damage taken, healing, end-of-floor HP and badges come from the game's own saved run; the player's own block from the run's stats.dat. Opens it in the full recap, screenshots each view and the exported image into the data folder, then closes. Inert otherwise.

- **`Tracker.Note(name.Length > 0 ? $"replay: no run called {name} in {runs.Root}" : $"replay: no runs in {runs....`** (`src/WhoCarried/UI/Replay.cs`)

  Never fall back to the newest run when one was named: that would quietly replay the wrong one.

