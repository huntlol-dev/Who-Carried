# 9. Run files on disk

- Status: Accepted
- Date: 2026-11-21

## Context

Each run is kept so the recap can be reopened, picked up again after Save & Quit, and replayed with today's rules. Co-op guests, resumes, older mod versions and Steam updates all complicate where files are and which run they belong to.

## Decision

Files live in the game's save folder, one folder per run named by start time and seed, the last 100 kept. A run is matched by its key, or by seed when the game loads a save (a guest's clock differs from the host's). Old layouts are moved once and never overwrite anything. Replays rebuild from events.log with today's rules.

## Consequences

Folders not named like a run are never touched. The migration code can go once players have moved over (tracked in [#10](https://github.com/huntlol-dev/Who-Carried/issues/10)).

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class LogReplay`** (`src/WhoCarried/Core/LogReplay.cs`)

  Rebuilds a run's stats from the events.log the mod wrote while it was played, applying today's rules: block removed is kept apart from damage dealt, and pet attacks are split by what triggered them. Stats an older log never recorded (creation in older logs, Strength-loss prevention, in-fight HP lows, support given to teammates, deaths) stay empty. What enemy debuffs cost is never logged at all (checked 2026-11-21), so a replay never has it, whatever the log's age.

- **`private static readonly Regex Header = new(@"^(?:Who Carried|Run Recap) v\S+ - run (\S+) started", RegexOpt...`** (`src/WhoCarried/Core/LogReplay.cs`) · also a comment in the code

  Logs written before the rename start with "Run Recap".

- **`public static string ResumedLine(string runKey, int fightsRestored)`** (`src/WhoCarried/Core/LogReplay.cs`)

  Written when a saved run is picked up again. Its key wins over the header's: see `RunFolders.FindResumable`.

- **`public static string BuffBonusLine(string giver, SourceRef buff, int amount, string hitter, string detail)`** (`src/WhoCarried/Core/LogReplay.cs`) · also a comment in the code

  Extra damage a teammate's hit did because of a buff this player gave them (Strength), which `Parse` reads back as a buff bonus. Worded so the Vulnerable-style "bonus via" pattern never matches it.

- **`if (players.Any(p => p.NetId == id)) continue; // listed again after a Save & Quit resume`** (`src/WhoCarried/Core/LogReplay.cs`)

  listed again after a Save & Quit resume

- **`if (m.Groups[3].Value == "victory") victory = true;`** (`src/WhoCarried/Core/LogReplay.cs`) · also a comment in the code

  A victory is final: some mods end the run a second time as a defeat.

- **`public static class OldRunFiles`** (`src/WhoCarried/Core/OldRunFiles.cs`)

  Moves the run files older versions kept in the data folder's root (current_run.dat with events.log, and the ".previous" pair) into their runs\ folders, once. Each file's run comes from inside it; a stats file and a log go together when their seeds match (a co-op guest's log header and stats can have different start times). A file whose partner already moved on an earlier start joins it there. A file whose run can't be read stays where it is, and nothing already in runs\ is ever overwritten. What fails is tried again on the next start. Never throws. Can come out once nearly everyone has been through it.

- **`if (statsKey.Length > 0 && logKey.Length > 0 && RunFolders.Seed(statsKey) == RunFolders.Seed(logKey))`** (`src/WhoCarried/Core/OldRunFiles.cs`)

  Together when they're the same run: the folder is named from the stats, which carry the latest key.

- **`bool statsInRoot = File.Exists(statsPath), logInRoot = File.Exists(logPath);`** (`src/WhoCarried/Core/OldRunFiles.cs`) · also a comment in the code

  Both looked at before either moves: the log mustn't take its stats file's move for the partner being gone.

- **`public sealed class RunFolders(string root)`** (`src/WhoCarried/Core/RunFolders.cs`)

  The runs\ folder: one folder per run, named yyyy-MM-dd_HHmm_SEED (with -2, -3… on a clash), holding the run's stats.dat, events.log, run.json and summary.json. A run's files never move once written. Folders not named like a run are never read or deleted: they're the player's.

- **`public int Prune(int keep, string? active, Action<string>? onError = null) => Prune(keep, active, onError, ...`** (`src/WhoCarried/Core/RunFolders.cs`)

  Deletes the least recently played runs until `keep` are left. Never deletes `active`, which counts towards the ones kept. A folder that can't be deleted is reported and skipped; so is one whose last-played time can't be read (it might be the newest), and it doesn't count towards `keep`. 
  - Returns: How many folders were deleted.

- **`public Resumable? FindResumable(string runKey, bool loadedFromSave)`** (`src/WhoCarried/Core/RunFolders.cs`)

  The unfinished run the game is starting again, or null. Only folders named for this run's seed are opened. A folder whose stats have exactly `runKey` wins; when the game is loading a saved run, the seed alone is enough: a co-op guest's new run is stamped with the guest's clock, but the save it loads later carries the host's. Of several, the one played most recently. Never throws.

- **`if (!first) healed[id] = healed.GetValueOrDefault(id) + Int(p, "hp_healed");`** (`src/WhoCarried/Core/RunHistory.cs`) · also a comment in the code

  The run's first point records the starting HP as "healed" (0 -> start HP); that isn't healing.

- **`public sealed class RunInfo`** (`src/WhoCarried/Core/RunInfo.cs`)

  What a run was played with, saved as run.json in its folder: so a later run history can show an old run after mods were turned off, updated, or the game changed branch. Rewritten each time the run is picked up again, so it describes the latest session. A field the game wouldn't give is "unknown".

- **`public static class RunLibrary`** (`src/WhoCarried/Core/RunLibrary.cs`)

  Reads the kept run folders into entries for the history page. Reading never writes, and never throws.

- **`public sealed class RunSummary`** (`src/WhoCarried/Core/RunSummary.cs`)

  What a run history list needs from a run, saved as summary.json in its folder: the outcome, the run's facts, and each player's damage, defense totals and deck. Written by the tracker; a reader never needs the game to show it.

- **`if (!stats.Finished || stats.Victory == null)`** (`src/WhoCarried/Core/SavedRun.cs`)

  stats.dat wins on disagreement; the game's saved run (which exists only for a finished run) fills a missing result.

- **`healed[stats.PlayerId] = healed.GetValueOrDefault(stats.PlayerId) + (firstPoint ? 0 : stats.HpHealed);`** (`src/WhoCarried/Game/GameReader.cs`) · also a comment in the code

  The run's first point records the starting HP as "healed" (0 -> start HP); that isn't healing.

- **`public static string RunKey(IRunState run)`** (`src/WhoCarried/Game/GameReader.cs`)

  Seed + the run's start time (set before RunStarted fires). Stable across Save & Quit, except that a co-op guest's first reload swaps its own start time for the host's.

- **`public static void Init(string modDir)`** (`src/WhoCarried/Game/Tracker.cs`)

  The mod's files live in the game's own save folder (user://: %APPDATA%\SlayTheSpire2 on Windows, ~/.local/share/SlayTheSpire2 on Linux, ~/Library/Application Support/SlayTheSpire2 on a Mac), not beside the DLL: Steam replaces a Workshop mod's folder when it updates, and on a Mac the mods folder is inside the game's app. Files an older version left in data/ beside the DLL are moved over, and the single run older versions kept is moved into runs\.

- **`_log = _modLog; // until the run's folder is chosen, so a failure to make it lands in mod.log, not the last...`** (`src/WhoCarried/Game/Tracker.cs`)

  until the run's folder is chosen, so a failure to make it lands in mod.log, not the last run's log

- **`Save(); // a run left before its first fight ends still has a stats.dat to resume from`** (`src/WhoCarried/Game/Tracker.cs`)

  a run left before its first fight ends still has a stats.dat to resume from

- **`if (_stats.Finished && _stats.Victory == true && !isVictory)`** (`src/WhoCarried/Game/Tracker.cs`) · also a comment in the code

  The Heart of the Spire mod ends a won run a second time as a defeat; the game's own history keeps the win.

- **`RunStats? saved = RunStatsStore.Load(Path.Combine(folder, RunFolders.StatsFile));`** (`src/WhoCarried/UI/Replay.cs`)

  The player's own block isn't in the log; the run's saved stats have it. Same folder, same run, even when a guest's log and stats carry different start times.

- **`if (history != null)`** (`src/WhoCarried/UI/Replay.cs`)

  The game's saved run has everyone's badges (logs from before badges were recorded don't).

- **`foreach (FightBucket fight in log.Stats.Fights.Where(f => f.Room.Length == 0))`** (`src/WhoCarried/UI/Replay.cs`)

  Logs from before fights recorded their room: take it from the saved run's map, by floor.

