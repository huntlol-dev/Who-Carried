# Run history — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A page inside the recap window lists the kept runs, filters and sorts them, and opens any of them in the recap, decks included.

**Architecture:** Three plain-C# pieces in `Core` carry every rule and are unit-tested: `RunSummary` (the new `summary.json`), `RunLibrary` (run folders → `RunEntry` list) and `HistoryList` (filters, counts, teammates, sorting, date groups). `Core/SavedRun` builds a `RecapView` for an older run. `UI/HistoryPage` only draws and reports clicks; `UI/RecapUi` owns what is open, the session's remembered view and the background read. `Game/Tracker` writes the summary next to `stats.dat`.

**Tech Stack:** C# / .NET 9, Godot controls built in code (`Kit`, `HewnStone`, `RecapTheme`), System.Text.Json source generation (`WhoCarriedJson`), the repo's console test runner.

**Spec:** [Run history](../specs/2026-11-11-run-history-design.md). Read it first. The clickable mockup is `docs/mockups/run-history/ledger.html` (local only; serve it with the `run-history` entry in `.claude/launch.json`). Where the spec and the mockup differ, the spec wins.

## Global constraints

- Work on a new branch `feat/run-history` cut from `main`. Commit after each task as its steps say. Don't push. It lands on `main` by fast-forward.
- Build and test with `C:\Program Files\dotnet\dotnet.exe` (the x86 dotnet first on PATH can't see the .NET 9 SDK). In bash:
  - build: `"/c/Program Files/dotnet/dotnet.exe" build src/WhoCarried -c Release`
  - all tests: `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests`
  - some tests: add `-- <part of the test name>`, e.g. `-- HistoryList`
- `src/WhoCarried/Core` stays free of Godot and game types: the test project compiles it directly.
- **Every new on-screen string goes into `eng.json` and `zhs.json` in the same commit.** `LocalizationTests` fails otherwise. Task 5 adds them all.
- **Reading never writes.** Nothing in this feature creates, changes, moves or deletes a file in a run's folder except `Tracker` writing `summary.json` for the run being played. The 100-run limit deletes by last-write time.
- Nothing throws into the game. Every entry point from the game or a button (`RecapUi`, `HistoryPage` callbacks, `Tracker`) catches, logs with `Tracker.LogError`, and leaves the recap working.
- **The owner plays on this machine.** Their real runs are in `%APPDATA%\SlayTheSpire2\WhoCarried\runs\`. Unit tests use temp folders only. Never move, rename or delete a real run file. Don't deploy or launch the game before Task 12, which has its own rules.
- Run files hold real players' names and Steam IDs. Don't print them into the chat, commit messages or test data; tests use made-up names and ids.
- Sizes in the spec and in this plan are the mockup's, on a 1440 × 810 layout. The recap's design space is 1600 × 900, so `HistoryPage` converts with `static float D(float mock) => mock * 10f / 9f` and passes the result to `Kit` (`k.U(D(66))`, `k.At(…, D(36), D(118))`). Font sizes convert the same way.
- One icon, one meaning: "?" is only "this character's mod is turned off"; the blank circle is only "character not saved".
- File and format names are fixed: `summary.json`, `RunSummary.CurrentFormat = 1`, `RunInfo.CurrentFormat = 2`. JSON is written by `WhoCarriedJson` with its default PascalCase names.
- Commit messages end with a `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>` paragraph.

## Review focus

1. **The run being played is half-written when the page reads it** (the background read meets `stats.dat` mid-save). The live run must not show as "can't be read". Its entry is built from memory, not disk. Task 3 tests `EntryFromLoadedPartsMatchesEntryFromDisk`; Task 11 uses `RunLibrary.Entry(…)` with `Tracker.Stats` for the live run.
2. **A lobby with more than four players** (modded). A row has room for three teammates. With more, it shows the first two and a "+N" slot whose tooltip lists the rest; the side panel lists everyone and scrolls. Task 4 tests `RowSlotsShowTwoAndACountPastThree`.
3. **A name that is empty, only spaces, or looks like markup** (`[b]x[/b]`, a newline). Empty becomes "Unknown player"; names are drawn with `Label`, never `RichTextLabel`, and newlines are replaced with spaces. Task 3 tests `BlankAndMultilineNamesAreCleaned`.
4. **A folder whose name passes the run-folder pattern but isn't a date** (`2026-13-45_9999_X`, or a clock set to 2099). It must be listed, not crash the page: the start falls back to the folder's last-played time. Task 3 tests `ImpossibleDateInFolderNameFallsBackToLastPlayed`.
5. **The same run in two folders** (a `-2` clash, or a guest's re-hosted run that got a second folder before 1.3.1's fix). Both are listed as separate rows; nothing is keyed by run key or seed. Task 3 tests `SameSeedTwiceGivesTwoEntries`; `HistoryList` selects by folder name.

## Files

| File | Change |
|---|---|
| `src/WhoCarried/Core/RunSummary.cs` | New: the `summary.json` record, save/load, building it from a run's numbers |
| `src/WhoCarried/Core/RunLibrary.cs` | New: `RunEntry`, `RunPlayer`, `RunResult`; reads `runs\` |
| `src/WhoCarried/Core/HistoryList.cs` | New: `HistoryFilter`, teammates, counts, sorting, date groups, row slots |
| `src/WhoCarried/Core/HistoryText.cs` | New: the day, long-date and month strings from our own catalog |
| `src/WhoCarried/Core/SavedRun.cs` | New: an older run's `RecapView` |
| `src/WhoCarried/Core/RunFolders.cs` | `SummaryFile`, `All()`, `StartOf(name)` |
| `src/WhoCarried/Core/RunInfo.cs` | `CurrentFormat = 2` |
| `src/WhoCarried/Core/WhoCarriedJson.cs` | Registers `RunSummary` |
| `src/WhoCarried/Core/RecapBuilder.cs` | `HeaderText(bool? victory, int act, int floor)` |
| `src/WhoCarried/Core/PadCursor.cs` | Nothing new in `PadCommand`; see Task 7 |
| `src/WhoCarried/Game/GameSavedRuns.cs` | New: find the game's saved run, card id → today's card (moved from `Replay.cs`) |
| `src/WhoCarried/Game/GameReader.cs` | `Header` calls `RecapBuilder.HeaderText` |
| `src/WhoCarried/Game/Tracker.cs` | Writes `summary.json`; exposes `RunDir` and `Runs` |
| `src/WhoCarried/UI/PadInput.cs` | Split: the input reader, and the recap's commands |
| `src/WhoCarried/UI/HistoryPage.cs` | New: the page |
| `src/WhoCarried/UI/HistoryRows.cs` | New: one row, the side panel, the special-case panels |
| `src/WhoCarried/UI/HistoryFilters.cs` | New: the filter row, the "More" menu, the brush stroke |
| `src/WhoCarried/UI/RecapPanel.cs` | "Run history" button; older-run title and "Back to latest run" |
| `src/WhoCarried/UI/RecapUi.cs` | Opening history, opening an older run, the session's view, the hotkey with no run |
| `src/WhoCarried/UI/Replay.cs` | Calls `GameSavedRuns` |
| `src/WhoCarried/UI/DevPreview.cs` | `history` flag: screenshots |
| `src/WhoCarried/Localization/eng.json`, `zhs.json` | Task 5's table |
| `tests/WhoCarried.Tests/RunSummaryTests.cs`, `RunLibraryTests.cs`, `HistoryListTests.cs`, `HistoryTextTests.cs`, `SavedRunTests.cs` | New |
| `tests/WhoCarried.Tests/RunInfoTests.cs` | Format 2 |
| `README.md`, `CHANGELOG.md`, `docs/README.md` | Docs |

---

### Task 1: RunSummary

**Files:**
- Create: `src/WhoCarried/Core/RunSummary.cs`, `tests/WhoCarried.Tests/RunSummaryTests.cs`
- Modify: `src/WhoCarried/Core/RunFolders.cs`, `src/WhoCarried/Core/RunInfo.cs`, `src/WhoCarried/Core/WhoCarriedJson.cs`, `tests/WhoCarried.Tests/RunInfoTests.cs`

**Interfaces:**
- Consumes: `RunStats` (`Finished`, `Victory`, `Players` keyed by player id as a string, `PlayerTotals.DamageDealt`), `RunFacts`, `DefenseTotals`, `DeckCard`.
- Produces:

```csharp
// RunFolders
public const string SummaryFile = "summary.json";

public sealed class RunSummary
{
    public const int CurrentFormat = 1;
    public int Format { get; set; } = CurrentFormat;
    public bool Finished { get; set; }
    public bool? Victory { get; set; }
    public int Floor { get; set; }
    public int Act { get; set; }
    public int Ascension { get; set; }
    public long Seconds { get; set; }
    public Dictionary<string, PlayerSummary> Players { get; set; } = new();   // key: player id, invariant

    public sealed class PlayerSummary
    {
        public int Damage { get; set; }
        public int Taken { get; set; }
        public int Healed { get; set; }
        public int LowestHp { get; set; }
        public int LowestHpMax { get; set; }
        public int Gold { get; set; }
        public List<CardSummary> Deck { get; set; } = new();
    }

    /// One card id at one upgrade level, and how many copies.
    public sealed class CardSummary
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public string Type { get; set; } = "";
        public string Rarity { get; set; } = "";
        public int Upgrades { get; set; }
        public int Count { get; set; } = 1;
    }

    public static RunSummary From(RunStats stats, RunFacts? facts,
        IReadOnlyDictionary<ulong, DefenseTotals> defense,
        IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> decks);
    public IReadOnlyDictionary<ulong, DefenseTotals> Defense();
    public IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> Decks();   // Count copies of each card, in saved order
    public RunFacts Facts(string seed);
    public static void Save(RunSummary summary, string path);              // temp file, then rename, like RunInfo.Save
    public static RunSummary? Load(string path);                           // null if missing or unreadable; never throws
}
```

- [ ] **Step 1: Write the failing tests** in `RunSummaryTests.cs`, in `RunInfoTests`' style (`[Test] public static void`, `Check.Equal(expected, actual, "what")`, a temp path under `Path.GetTempPath()/whocarried-tests/<guid>`):
  - `FromGroupsCopiesOfACard`: a deck of `Strike`+0 ×3, `Strike`+1 ×1, `Bash`+0 ×1 gives three `CardSummary` entries with counts 3, 1, 1, in first-seen order.
  - `FromTakesDamageFromStatsAndTheRestFromTheGame`: stats with player `"7"` at `DamageDealt = 3578`, defense `new DefenseTotals(120, 45, 9, 70, 310)`, facts `new RunFacts(43, 6, 4899, "SEED", 3)` → `Players["7"]` has 3578 / 120 / 45 / 9 / 70 / 310, and `Floor` 43, `Ascension` 6, `Seconds` 4899, `Act` 3.
  - `APlayerOnlyInStatsStillGetsAnEntry`: no defense and no deck for a player in stats → an entry with their damage and zeros.
  - `RoundTripKeepsEverything`: `Save`, `Load`, then `Decks()[7UL].Count == 5` and `Defense()[7UL].Gold == 310`, `Facts("SEED").Floor == 43`.
  - `MissingFileLoadsNull`, `BrokenFileLoadsNull` (file content `{ not json`).
  - In `RunInfoTests`: `Check.Equal(2, RunInfo.CurrentFormat, "format")`.
- [ ] **Step 2: Run** `-- RunSummary`. Expected: build fails, `RunSummary` not found.
- [ ] **Step 3: Implement** `RunSummary`, add `[JsonSerializable(typeof(RunSummary))]`, add `SummaryFile`, set `RunInfo.CurrentFormat = 2`.
- [ ] **Step 4: Run all tests.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: summary.json record for a run's decks and totals`.

### Task 2: Tracker writes summary.json

**Files:**
- Modify: `src/WhoCarried/Game/Tracker.cs` (`Save()` at about line 828; `_runDir`, `_runs`)

**Interfaces:**
- Consumes: `RunSummary.From`, `RunSummary.Save`, `GameReader.Facts(run)`, `GameReader.Defense(run)`, `GameReader.Decks(run)`.
- Produces: `public static string? RunDir => _runDir;` and `public static RunFolders? Runs => _runs;` on `Tracker`.

- [ ] **Step 1: In `Save()`, after `stats.dat` is written**, if `_runDir != null && _run != null`, build the summary and save it to `Path.Combine(_runDir, RunFolders.SummaryFile)`. Its own `try`/`catch` with `LogError("summary.json", e)`, so a failure never affects `stats.dat` or counting. Each of the three `GameReader` reads is wrapped on its own: one that throws gives an empty dictionary (or `null` facts), not a missing file.
- [ ] **Step 2: Add `RunDir` and `Runs`.**
- [ ] **Step 3: Build.** Expected: 0 errors, 0 new warnings. All tests still pass.
- [ ] **Step 4: Commit** `feat: save each run's decks, damage taken, healing and gold`.

(Checked in the game in Task 12, M1.)

### Task 3: RunLibrary

**Files:**
- Create: `src/WhoCarried/Core/RunLibrary.cs`, `tests/WhoCarried.Tests/RunLibraryTests.cs`
- Modify: `src/WhoCarried/Core/RunFolders.cs`

**Interfaces:**
- Consumes: `RunStatsStore.Load`, `RunInfo.Load`, `RunSummary.Load`, `RunFolders.LastPlayed`, `RunFolders.Seed`.
- Produces:

```csharp
// RunFolders
public IReadOnlyList<string> All();                      // full paths of every folder named like a run; never throws
public static DateTime? StartOf(string folderName);      // "2026-11-07_2205_SEED" → 7 Nov 2026 22:05 local; null if not a real date

public enum RunResult { Victory, Defeat, Unfinished, Unreadable }

/// Name is "" when not known. CharacterId is "" when not saved.
public sealed record RunPlayer(string Id, string Name, string CharacterId, string CharacterName, string ColorHex, int Damage);

public sealed record RunEntry(
    string Folder,                    // full path
    string Name,                      // folder name: the entry's identity everywhere
    DateTime Started,
    DateTime LastPlayed,
    RunResult Result,
    IReadOnlyList<RunPlayer> Players, // you first; empty when Unreadable
    int Floor,                        // 0 = unknown
    int? Ascension,                   // null = not saved
    long? Seconds,                    // null = not saved
    bool HasInfo,                     // run.json was read
    bool HasSummary,                  // summary.json was read
    string Seed, string GameBuild, string ModVersion, int Mods)
{
    public int TeamDamage => Players.Sum(p => p.Damage);
    public RunPlayer? Top => Players.Count > 1 ? Players.MaxBy(p => p.Damage) : null;
    public bool Solo => Players.Count == 1;
}

public static class RunLibrary
{
    /// Every run, newest start first. Names missing from one run are borrowed from the most recent other run with that id.
    public static IReadOnlyList<RunEntry> Read(RunFolders runs);
    public static RunEntry ReadOne(string folder);
    /// The same entry from parts already in memory (the run being played).
    public static RunEntry Entry(string folder, DateTime lastPlayed, RunStats? stats, RunInfo? info, RunSummary? summary);
    public static string CleanName(string? name);        // trims, newlines and tabs → spaces, "" for blank
}
```

Rules `Entry` applies:
- `stats == null` → `Result = Unreadable`, no players, `Started` from the name.
- `Started` = `RunFolders.StartOf(name)`, else `lastPlayed`.
- `Result`: `Finished && Victory == true` → Victory; `Finished` → Defeat; else Unfinished.
- Players: `info.Players` in order when there is an `info`; otherwise one player per key of `stats.Players`, with empty name and character. Damage comes from `summary` when it has that player, otherwise `stats.Players[id].DamageDealt`.
- You first: the player whose id equals `info.LocalPlayer`; if none matches, the order is left alone (a solo run's only player is you either way).
- `Floor`: `summary.Floor` if there is a summary, otherwise the last entry of `stats.Fights`' floor, otherwise 0.
- `Ascension`, `Seconds`: from the summary, otherwise null.
- `Seed` from the run key in stats, else from the folder name after the 16-character prefix.

- [ ] **Step 1: Write the failing tests** (`RunLibraryTests.cs`; a helper `Folder(root, name, stats?, info?, summary?)` writes real files into a temp `runs` folder):
  - `FullRunReadsEverything`: result, floor 43, ascension 6, seconds, four players with damage, `HasInfo && HasSummary`, team damage is the sum, `Top` is the highest.
  - `LocalPlayerComesFirst`: `info.LocalPlayer` is the third of four → index 0; the others keep their order.
  - `NoSummaryUsesStatsAndLastFightFloor`: `Ascension == null`, `Seconds == null`, floor = last fight's floor, damage from stats.
  - `NoInfoBorrowsNamesByIdFromOtherRuns`: run A has no `run.json`, run B (newer) names id `"7"` "Jo" → A's player `"7"` is "Jo", an id seen nowhere else stays `""`, and `CharacterId == ""`.
  - `UnreadableStatsGivesAnUnreadableEntry`: `stats.dat` = `garbage` → `RunResult.Unreadable`, no players, `Started` from the folder name.
  - `FoldersNotNamedLikeRunsAreIgnored`: a `backup` folder and a file in `runs\` → not listed.
  - `ReadingChangesNoLastWriteTime`: record every file's `LastWriteTimeUtc` in two run folders, `Read`, compare.
  - `SortedNewestStartFirst`.
  - `EntryFromLoadedPartsMatchesEntryFromDisk` (review focus 1): `Entry(folder, lastPlayed, stats, info, summary)` equals `ReadOne(folder)` field by field.
  - `BlankAndMultilineNamesAreCleaned` (review focus 3): `"  "` → `""`; `"a\nb"` → `"a b"`; `"[b]x[/b]"` is kept as typed.
  - `ImpossibleDateInFolderNameFallsBackToLastPlayed` (review focus 4): folder `2026-13-45_9999_X` → `Started == LastPlayed`, no throw.
  - `SameSeedTwiceGivesTwoEntries` (review focus 5): `…_SEED` and `…_SEED-2` → two entries with different `Name`.
  - `StartOfParsesAFolderName`, `StartOfRefusesAnImpossibleDate`.
- [ ] **Step 2: Run** `-- RunLibrary`. Expected: build fails.
- [ ] **Step 3: Implement.** `Read` is two passes: `ReadOne` for each folder, then fill empty names from a dictionary of id → name taken from the entry with the newest `LastPlayed` that has one. Every file read is caught per folder: one bad folder never loses the list.
- [ ] **Step 4: Run all tests.** Expected: pass.
- [ ] **Step 5: Commit** `feat: read the kept runs into a list`.

### Task 4: HistoryList — filters, teammates, row slots

**Files:**
- Create: `src/WhoCarried/Core/HistoryList.cs`, `tests/WhoCarried.Tests/HistoryListTests.cs`

**Interfaces:**
- Consumes: `RunEntry`, `RunPlayer`, `RunResult`.
- Produces:

```csharp
public enum WhoFilter { All, Coop, Solo }

public sealed record HistoryFilter(WhoFilter Who = WhoFilter.All, RunResult? Result = null, string? MateId = null)
{
    public bool Any => Who != WhoFilter.All || Result != null || MateId != null;
    public HistoryFilter WithWho(WhoFilter who);        // Solo clears MateId
    public HistoryFilter ToggleResult(RunResult result); // same result again → null
    public HistoryFilter ToggleMate(string id);          // same id again → null; a mate while Solo → Who = All
    public bool Matches(RunEntry run);
}

public sealed record Mate(string Id, string Name, int Runs);   // Name: from their most recently played run; "" if never known

public sealed record RowSlots(IReadOnlyList<RunPlayer> Shown, IReadOnlyList<RunPlayer> Hidden);

public static class HistoryList
{
    public const int TopMates = 3;
    public const int TeammateSlots = 3;

    public static IReadOnlyList<RunEntry> Filter(IReadOnlyList<RunEntry> runs, HistoryFilter filter);
    public static int Count(IReadOnlyList<RunEntry> runs, HistoryFilter filter);
    /// Everyone you've played with, most runs together first, then by name. Counts ignore the current filter.
    public static IReadOnlyList<Mate> Mates(IReadOnlyList<RunEntry> runs);
    /// The name a player goes by now, or null when the given name is already it or none is known.
    public static string? RenamedTo(IReadOnlyList<Mate> mates, RunPlayer player);
    /// Teammates for a row: all of them up to three; past three, the first two shown and the rest hidden.
    public static RowSlots Slots(RunEntry run);
}
```

`Matches`: `Unreadable` runs match only `Who == All` with no result and no mate. `Coop` = more than one player. Teammates are a run's players after the first. A teammate with an empty id never matches a mate.

The number a filter choice shows is `Count(runs, filter after that click)`; with a mate chosen while `Who == Solo`, the click's filter has `Who == All`, so that is what's counted.

- [ ] **Step 1: Write the failing tests** on a fixed list built in the test (ten made-up runs: mixed solo and co-op, victories, defeats, one unfinished, one unreadable; teammates "Jo" in five, "Sam" in four, "Ash" in two, "Pim" in one, and "Sam" called "Sammich" in his two oldest):
  - `AllCountsEveryRunIncludingUnreadable`, `CoopAndSoloSplitTheReadableRuns`.
  - `ResultFilterMatchesOnlyThatResult` (Unfinished matches neither Victory nor Defeat).
  - `FiltersCombine`: Coop + Victory + Jo → the exact folder names expected.
  - `ToggleResultTwiceClearsIt`, `SoloClearsTheMate`, `PickingAMateWhileSoloSwitchesToAll`.
  - `MatesAreOrderedByRunsTogether`: Jo 5, Sam 4, Ash 2, Pim 1.
  - `ARenamedPlayerIsOneMateUnderTheirLatestName`: one "Sam" with 4 runs, no "Sammich".
  - `RenamedToGivesTheNewNameOnlyForOldRows`: "Sammich" → "Sam"; "Sam" → null.
  - `TwoPlayersWithTheSameNameAreTwoMates` (different ids).
  - `MateCountFollowsTheOtherFilters`: `Count` with Victory + Jo.
  - `AChoiceThatWouldShowNothingCountsZero`.
  - `RowSlotsShowAllUpToThree`; `RowSlotsShowTwoAndACountPastThree` (review focus 2): five teammates → `Shown.Count == 2`, `Hidden.Count == 3`.
- [ ] **Step 2: Run** `-- HistoryList`. Expected: build fails.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all tests.** Expected: pass.
- [ ] **Step 5: Commit** `feat: run history filters and teammates`.

### Task 5: Sorting, date groups, and the text

**Files:**
- Create: `src/WhoCarried/Core/HistoryText.cs`, `tests/WhoCarried.Tests/HistoryTextTests.cs`
- Modify: `src/WhoCarried/Core/HistoryList.cs`, `tests/WhoCarried.Tests/HistoryListTests.cs`, `src/WhoCarried/Localization/eng.json`, `zhs.json`

**Interfaces:**
- Produces:

```csharp
public enum HistorySort { Started, Floor, Ascension }
public enum DateGroupKind { Today, Yesterday, Last7Days, Month }
public readonly record struct DateGroup(DateGroupKind Kind, int Year = 0, int Month = 0);

// HistoryList
public static IReadOnlyList<RunEntry> Sort(IReadOnlyList<RunEntry> runs, HistorySort by, bool descending);
public static DateGroup GroupOf(DateTime started, DateTime today);
/// The selection after the visible rows changed: kept if still visible, otherwise the first visible, otherwise null.
public static string? Select(IReadOnlyList<RunEntry> visible, string? selected);

public static class HistoryText
{
    public static string Day(DateTime started, DateTime today);        // "Today", "Yesterday", "Sat 7 Nov"
    public static string LongDate(DateTime started);                    // "Saturday 7 November"
    public static string Group(DateGroup group, DateTime today);        // "Today", "Last 7 days", "October", "December 2025"
    public static string Time(DateTime started);                        // "22:05", always 24-hour
    public static string Runs(int n);                                   // "1 run" / "46 runs"
    public static string Name(string name);                             // "" → "Unknown player"
}
```

Rules:
- `Sort`: `Started` by start time. `Floor` and `Ascension` by that number, ties by start time newest first. An entry with no value (unreadable, or ascension not saved) sorts last in both directions.
- `GroupOf` uses calendar dates, not 24-hour spans: the same date as `today` → Today; one day before → Yesterday; two to six days before → Last7Days; otherwise Month with its year and month. A start after `today` (a clock set forward) → Today.
- `Group` adds the year only when it isn't `today`'s year.

Strings (all under `WHO_CARRIED.history.`; `{n}` are `string.Format` slots):

| Key | English | Chinese |
|---|---|---|
| `open` | Run history | 历史战绩 |
| `back` | Back to the recap | 返回战绩 |
| `back_word` | Back | 返回 |
| `latest` | Back to latest run | 回到最新一局 |
| `open_run` | Open this run's recap | 查看这局战绩 |
| `clear` | Clear filters | 清除筛选 |
| `more` | More | 更多 |
| `kept` | {0} kept on this PC | 本机已保存 {0} |
| `showing` | Showing {0} of {1} | 显示 {1}中的 {0} 局 |
| `run_one` | 1 run | 1 局 |
| `runs` | {0} runs | {0} 局 |
| `who.all` | All | 全部 |
| `who.coop` | Co-op | 多人 |
| `who.solo` | Solo | 单人 |
| `result.victories` | Victories | 胜利 |
| `result.defeats` | Defeats | 失败 |
| `played_with` | Played with | 队友 |
| `everyone_else` | Everyone else | 其他队友 |
| `players` | {0} players | {0} 人 |
| `col.started` | Started | 开始时间 |
| `col.who` | Who played | 玩家 |
| `col.result` | Result | 结果 |
| `col.floor` | Floor | 层数 |
| `col.asc` | Asc. | 进阶 |
| `col.team` | Team damage | 全队伤害 |
| `col.top` | Most damage | 伤害最高 |
| `unfinished` | Unfinished | 未完成 |
| `unreadable` | Can't be read | 无法读取 |
| `unreadable_row` | This run can't be read | 这局无法读取 |
| `today` | Today | 今天 |
| `yesterday` | Yesterday | 昨天 |
| `last7` | Last 7 days | 最近 7 天 |
| `latest_tag` | LATEST | 最新 |
| `day` | {0} {1} {2} | {2}{1}日 {0} |
| `long_date` | {0} {1} {2} | {2}{1}日 {0} |
| `month_year` | {0} {1} | {1}年{0} |
| `month.1` … `month.12` | January … December | 1月 … 12月 |
| `month_short.1` … `.12` | Jan … Dec | 1月 … 12月 |
| `weekday.0` … `.6` (Sunday first) | Sunday … Saturday | 星期日 … 星期六 |
| `weekday_short.0` … `.6` | Sun … Sat | 周日 … 周六 |
| `started` | Started {0} | {0} 开始 |
| `latest_run` | your latest run | 最新一局 |
| `damage_dealt` | Damage dealt | 造成伤害 |
| `unknown_player` | Unknown player | 未知玩家 |
| `solo_row` | Solo | 单人 |
| `more_players` | +{0} | +{0} |
| `tip.mod_off` | This character's mod is turned off | 该角色的 Mod 已关闭 |
| `tip.no_character` | Character not saved | 未保存角色 |
| `tip.renamed` | Now called {0} | 现用名：{0} |
| `note.mod_off` | {0} comes from a mod that is turned off. The numbers are all here; that character's picture and cards show as plain text. | {0}来自已关闭的 Mod。数据完整，但该角色的头像和卡牌仅以文字显示。 |
| `note.no_info` | Some details of this run weren't saved. The numbers are all here. The characters are missing, and a player's name shows only if they are in another of your runs. | 这局的部分信息未保存。数据完整，但缺少角色信息；只有在你其他对局中出现过的玩家才会显示名字。 |
| `note.unreadable` | This run's saved file is damaged or incomplete, so there is nothing to show for it. Your other runs aren't affected. | 这局的存档已损坏或不完整，无法显示。其他对局不受影响。 |
| `note.no_summary` | Decks, damage taken, healing and gold weren't saved for this run. | 这局未保存牌组、承受伤害、治疗和金币。 |
| `folder` | Folder {0} | 文件夹 {0} |
| `footer` | Seed {0} · game {1} · Who Carried? {2} · {3} mods | 种子 {0} · 游戏 {1} · Who Carried? {2} · {3} 个 Mod |
| `footer_no_info` | Seed {0} · game and mod versions not saved | 种子 {0} · 未保存游戏和 Mod 版本 |
| `empty.title` | No runs yet | 还没有对局 |
| `empty.text` | Your runs are listed here once you've been in a fight. The last 100 are kept on this PC. | 进行过战斗后，对局会显示在这里。本机保留最近 100 局。 |
| `first` | This is your first run with run history. Later runs are added above it, newest first, and the last 100 are kept on this PC. | 这是历史战绩记录的第一局。之后的对局会按时间由新到旧排在上方，本机保留最近 100 局。 |
| `no_match` | No runs match these filters. | 没有符合筛选条件的对局。 |
| `reading` | Reading your runs… | 正在读取对局… |
| `gone` | That run is no longer on this PC. | 这局已不在本机上。 |
| `hint.choose` | choose | 选择 |
| `hint.open` | open | 打开 |
| `title_old` | {0} · {1}, {2} | {0} · {1} {2} |

`day` and `long_date` take weekday, day number, month name (short names for `day`, long for `long_date`). `month_year` takes month name, year. `title_old` takes the result word, `Day`, `Time`. Results reuse the existing `WHO_CARRIED.result.victory` and `.defeat`; "Close" reuses `WHO_CARRIED.action.close`; "solo" in the panel reuses `WHO_CARRIED.summary.solo`.

- [ ] **Step 1: Write the failing tests.**
  - `HistoryListTests`: `SortByStartedBothWays`; `SortByFloorTiesGoNewestFirst`; `RunsWithoutAValueSortLastBothWays`; `GroupOf` with `today = 2026-11-09`: 9 Nov 00:01 → Today; 8 Nov 23:59 → Yesterday; 7 Nov and 3 Nov → Last7Days; 2 Nov → `Month(2026, 11)`; 31 Oct → `Month(2026, 10)`; 31 Dec 2025 → `Month(2025, 12)`; 10 Nov 2026 → Today. `SelectKeepsAVisibleSelection`, `SelectMovesToTheFirstVisible`, `SelectOfNothingIsNull`.
  - `HistoryTextTests` (English; set `Loc.Lookup = null` so the embedded English catalog is used): `Day(2026-11-07 22:05, today 2026-11-09) == "Sat 7 Nov"`, `"Today"`, `"Yesterday"`; `LongDate == "Saturday 7 November"`; `Group(Month(2026,10), today) == "October"`; `Group(Month(2025,12), today) == "December 2025"`; `Time == "22:05"`; `Runs(1) == "1 run"`, `Runs(46) == "46 runs"`; `Name("") == "Unknown player"`.
  - One Chinese check: with `Loc.Lookup` reading `Loc.Read("zhs")`, `Day(2026-11-07, today 2026-11-09) == "11月7日 周六"` and `Group(Month(2025,12), today) == "2025年12月"`. Restore `Loc.Lookup` in a `finally`.
- [ ] **Step 2: Run** `-- History`. Expected: build fails.
- [ ] **Step 3: Add every row of the table to `eng.json` and `zhs.json`** (keys in the files' existing alphabetical order), then implement `Sort`, `GroupOf`, `Select` and `HistoryText`.
- [ ] **Step 4: Run all tests**, `LocalizationTests` included. Expected: pass.
- [ ] **Step 5: Commit** `feat: run history sorting, date groups and text`.

### Task 6: An older run's recap

**Files:**
- Create: `src/WhoCarried/Core/SavedRun.cs`, `src/WhoCarried/Game/GameSavedRuns.cs`, `tests/WhoCarried.Tests/SavedRunTests.cs`
- Modify: `src/WhoCarried/Core/RecapBuilder.cs`, `src/WhoCarried/Game/GameReader.cs`, `src/WhoCarried/UI/Replay.cs`

**Interfaces:**
- Consumes: `RunStatsStore.Load`, `RunInfo.Load`, `RunSummary.Load`, `RunHistory`, `RecapBuilder.Build`, `PlayerInfo(NetId, Name, Character, ColorHex, CharacterId)`.
- Produces:

```csharp
// RecapBuilder
public static string HeaderText(bool? victory, int act, int floor);   // the three WHO_CARRIED.result.* texts GameReader.Header uses today

public sealed record SavedRun(RecapView View, DateTime Started, bool DetailsMissing)
{
    /// Null when stats.dat is missing or unreadable.
    /// gameRun: the game's own saved run, used only when the folder has no summary.json.
    /// card: turns a saved card into today's (name, type, rarity) when the game still has it; identity when null.
    public static SavedRun? Load(string folder, RunHistory? gameRun = null,
        Func<DeckCard, DeckCard>? card = null,
        Func<string, string, (string Title, string Description)>? badgeText = null);
}

// Game/GameSavedRuns.cs (moved out of Replay.cs unchanged in behaviour)
internal static class GameSavedRuns
{
    public static RunHistory? Find(string runKey);             // by the start time in the key; null if none or it doesn't parse
    public static CardModel? CardModelFor(string entry);
    public static DeckCard Card(string id, int upgrades);
    public static DeckCard Today(DeckCard saved);              // today's label/type/rarity when the model exists, else saved
    public static string Entry(string id);                     // "CARD.STRIKE" → "STRIKE"
}
```

Rules for `SavedRun.Load`:
- Players come from `run.json`; with none, one `PlayerInfo` per key of `stats.Players` named `HistoryText.Name("")`, grey (`RecapBuilder.GreyHex`), no character.
- With a summary: defense, decks and facts from it. Without one but with `gameRun`: as `Replay.cs` does today (lines 58–84), ascension, run time and floors included. With neither: empty defense and decks, `facts = new RunFacts(lastFightFloor, 0, 0, seed)`, and `DetailsMissing = true`.
- `victory` = `stats.Finished ? stats.Victory : null`; the header is `HeaderText(victory, facts.Act, facts.Floor)`.
- `Started` = `RunFolders.StartOf(folder name)`, else the folder's last-played time.

- [ ] **Step 1: Write the failing tests** (`SavedRunTests.cs`, temp folders):
  - `AFullFolderGivesTheSameViewAsTheLiveBuild`: build a `RunStats`, players, defense, decks and facts; `expected = RecapBuilder.Build(...)` with them; write the folder with `RunSummary.From(...)`; `SavedRun.Load(folder).View` has the same `Header`, `Victory`, `Overview` values, `Decks` (card counts and entries) and `Defense` rows as `expected`.
  - `NoSummaryAndNoGameRunLeavesDecksEmptyAndSaysSo`: `DetailsMissing`, `View.Decks.All(d => d.CardCount == 0)`, floor = last fight's floor, no throw.
  - `NoSummaryUsesTheGameRun`: a `RunHistory` with a deck and taken/healed → they're in the view; `DetailsMissing == false`.
  - `NoRunJsonNamesPlayersUnknown`.
  - `UnreadableStatsLoadsNull`.
  - `AnUnfinishedRunHasNoVictoryAndTheProgressHeader`.
  - `HeaderTextMatchesTheThreeCases`.
- [ ] **Step 2: Run** `-- SavedRun`. Expected: build fails.
- [ ] **Step 3: Implement** `HeaderText` (and make `GameReader.Header` call it), `SavedRun`, and `GameSavedRuns`; change `Replay.cs` to call `GameSavedRuns` and delete its private copies. `GameSavedRuns.Find` enumerates `*.run` under `OS.GetUserDataDir()` once per game session into a dictionary by file name, then looks up.
- [ ] **Step 4: Run all tests and build.** Expected: pass, 0 errors. `ReplayTests` unchanged and passing.
- [ ] **Step 5: Commit** `feat: build an older run's recap from its folder`.

### Task 7: PadInput — split the reader from the recap's commands

`PadInput` both reads input (focus, the game's bindings, holds and repeats) and acts on the recap. The history page needs the first half with different actions.

**Files:**
- Modify: `src/WhoCarried/UI/PadInput.cs`

**Interfaces:**
- Produces:

```csharp
internal sealed class PadInput
{
    /// Listens on root: takes key focus, translates every non-mouse press into a PadCommand and hands it to onCommand.
    /// onMouseMode runs when the game switches back to the mouse. Returns null when controller support is off.
    public static PadInput? Attach(Control root, Action<PadCommand> onCommand, Action? onMouseMode = null);
    /// The recap: unchanged behaviour.
    public static void Attach(PanelHandle panel);
    public void ReleaseHeld();   // what Do(Close) does today with _held.Clear()
}
```

- [ ] **Step 1: Move the recap-only parts** (`Do`, `Step`, `Refit`, `Show`, `ClearSelection`, `CurrentPad`, `_cursor`, `_cursorTab`, the `TabChanged` and `Live.On` hooks) into a private nested class `RecapCommands` that `Attach(PanelHandle)` builds and passes as `onCommand`. `Diagnostics`, `LastCommand`, `ControllerMode` and `_failed` stay on `PadInput`; `LastCommand` is set in the reader before `onCommand` runs. `HotkeyRebind.Consumes` stays in the reader.
- [ ] **Step 2: Build; run all tests.** Expected: pass.
- [ ] **Step 3: Commit** `refactor: PadInput reads input for any page`.

(The recap's controller behaviour is re-checked in Task 12 with the existing `preview.flag` pad run: `preview-12-pad-tab.png` to `preview-14-pad-fight.png` and its log lines must come out as before.)

### Task 8: HistoryPage — the page, the list and the side panel

**Files:**
- Create: `src/WhoCarried/UI/HistoryPage.cs`, `src/WhoCarried/UI/HistoryRows.cs`

**Interfaces:**
- Consumes: `RunEntry`, `HistoryList`, `HistoryText`, `Kit`, `HewnStone`, `RecapTheme`, `GameArt`, `RecapPanel.Coin`, `RecapTexts.PortraitKey`, `Table.Backdrop`, `PadHints`.
- Produces:

```csharp
/// What the page shows and remembers. One per game session, kept by RecapUi.
internal sealed class HistoryView
{
    public IReadOnlyList<RunEntry> Runs = Array.Empty<RunEntry>();
    public HistoryFilter Filter = new();
    public HistorySort Sort = HistorySort.Started;
    public bool Descending = true;
    public HashSet<DateGroup> Collapsed = new();
    public string? Selected;          // a RunEntry.Name
    public string? Latest;            // the most recently played run's Name
    public int Scroll;
    public bool Reading;              // true until the first read has come back
}

internal sealed record HistoryActions(Action<RunEntry> Open, Action Back, bool BackIsClose);

internal sealed record HistoryHandle(Control Root, Action Refresh, Action<PadCommand> Command);

internal static class HistoryPage
{
    public static HistoryHandle Create(HistoryView view, Func<string?, Texture2D?> icons, HistoryActions actions, DateTime today);
}

internal static class HistoryRows
{
    public const float RowHeight = 66;   // mockup px, as every size here
    public static Control Row(Kit k, RunEntry run, IReadOnlyList<Mate> mates, bool selected, bool latest, bool alt, DateTime today, Action<Control, string, string?> tip);
    public static Control Pane(Kit k, RunEntry run, IReadOnlyList<Mate> mates, bool latest, Action open, Action<Control, string, string?> tip);
    public static Control Portrait(Kit k, RunPlayer player, bool hasInfo, float size, Action<Control, string, string?> tip);
}
```

`tip(control, text, secondLine)` registers a hover tooltip (Task 9 supplies it; until then pass a no-op).

Layout, in mockup px (convert with `D`), on the 1440 × 810 stage:
- Root: full-rect `Control`, `MouseFilter = Stop`, `Table.Backdrop`, then a stage sized and centred exactly as `RecapPanel.Create` does.
- Header: the top-bar art as `RecapPanel.TopBar` draws it (extract its background into `RecapPanel.BarBackground(Kit k, float screenWidth)` and use it in both). Title "Who Carried? · " + `history.open` in gold, 28 px bold, at x 28. Then `history.kept` / `history.showing` in muted 17 px. At the right, the close key cap and the word `history.back_word`, built as `TopBar` builds Close (same `PadHints` glyph and `MouseOnly` cap), calling `actions.Back`.
- Filter row: y 70, x 36 to 1404, height 40, a 1 px `RecapTheme.Line` under it. Task 9 fills the left; this task puts the hints (`↑` `↓` `hint.choose`, `Enter` `hint.open` as `HewnStone.Cap`s, mouse-only) and a `HewnStone.Slab` (`Palette.Plain`) reading `history.back`, or `action.close` when `actions.BackIsClose`, at the right.
- List: a `ScrollContainer` at x 36, y 118, width 904, down to the bottom. Column widths 124 / flexible / 86 / 58 / 56 / 108 / 126, gap 10, row padding 16 left and 14 right. A sticky heading row 30 px high (`history.col.*`, caps, 12 px, letter-spaced, on `#172131`).
- Group heading: gold 14 px semi-bold, "−" or "+", the group's text, then `HistoryText.Runs(n)` in faint 13 px. Only when sorted by Started.
- Row (66 high, radius 9, alternate rows 2.2 % white, hover 6 % white, selected gold 9 % with a 1.5 px gold 60 % border, a 3 px result-coloured bar at the left edge):
  - Started: `HistoryText.Day` 17 px semi-bold, the gold `latest_tag` (11 px bold, dark text on gold, radius 4) for the latest run; under it `HistoryText.Time` in muted 14 px.
  - Who played: your portrait 40 px, gap 10, then each `HistoryList.Slots(run).Shown` teammate in a 60 px slot: a 34 px portrait, under it the name in 14 px `#cdd4de`, centred, clipped with "…" (`Label.ClipText = true`, `TextOverrunBehavior = TrimEllipsis`), gap 6 between slots. If `Hidden.Count > 0`, one more slot: a 34 px dark circle reading `more_players`, with a tooltip listing the hidden names. A solo run: your portrait and `solo_row` in muted 15 px.
  - Result: 16.5 px bold; Victory `RecapTheme.Gold`, Defeat `RecapTheme.Taken`, Unfinished `RecapTheme.Muted`.
  - Floor, Asc.: `GameArt.Floor` / `GameArt.Ascension` icon and the number, 17 px semi-bold, right-aligned; "—" when `Floor == 0` or `Ascension == null`.
  - Team damage: `Kit.Num`, right-aligned.
  - Most damage: `run.Top`'s name (clipped) and its share as "37%" in muted; "—" for a solo run.
  - Unreadable: date and time in faint, `unreadable_row` in faint italic in the Who played cell, "—" in every other cell, bar colour `#4d596b`.
- Portrait (`HistoryRows.Portrait`): `RecapPanel.Coin` ringed with the player's colour when the icon for `RecapTexts.PortraitKey(player.CharacterId)` exists. If the id is set but no icon is found: a grey-ringed coin with "?" and the `tip.mod_off` tooltip. If `CharacterId == ""`: a blank grey-ringed coin with the `tip.no_character` tooltip.
- Side panel: x 962, y 122, width 442, to 22 px above the bottom; `rgba(11,15,22,.66)`, 1 px 10 % white border, radius 13, padding 18/22/14. Contents top to bottom:
  - `HistoryText.LongDate` 25 px bold.
  - `history.started` + " · " + `history.players` or solo, + " · " + `latest_run` for the latest; muted 15.5 px.
  - Facts line, gap 12, 19 px bold: the result in a plaque (12 px caps, `RecapTheme.Plaque` fill, 1.5 px border in the result colour, pill), then floor, ascension, length (`RecapTexts.Duration`, `GameArt.Timer`), team damage (`GameArt.Swords`); a fact with no value is left out.
  - `damage_dealt` in caps, then every player, most damage first: rank, 36 px portrait, name 17 px semi-bold in the player's colour (plain text colour when there's no character), `CharacterName` in muted 14 px, a 4 px bar scaled to the top player, the number, the share. In a `ScrollContainer` when there are more than five.
  - A note box (`note.mod_off` with the saved character name, `note.no_info`) when it applies.
  - The gold button: `open_run` with an `Enter` cap, full width, 20 px, calling `open`.
  - Footer 13 px faint: `footer`, or `footer_no_info` when `!HasInfo`.
  - Unreadable: date, `history.started`, the grey `unreadable` plaque, `note.unreadable`, footer `history.folder`. No button.
- The arrow: a 14 px square rotated 45°, on the panel's left edge, level with the selected row's middle; hidden when that row is collapsed away or outside the list's visible part. Repositioned on scroll.
- States: `view.Reading` and no runs → `history.reading` after 150 ms. No runs → `empty.title` (26 px bold) and `empty.text`, no panel. One run → the row, then `history.first`.
- Selection: a click selects; a second click within 400 ms on the same row, or the gold button, calls `actions.Open`. Arriving, the selected row is scrolled into view (`view.Scroll` first, then nearest edge).
- `Refresh` rebuilds rows and panel from `view` and keeps the scroll position. `Command` is filled in Task 10 (`_ => { }` for now).

- [ ] **Step 1: Build the page as above.** No unit tests: `Core` holds the rules, and the page is checked by screenshot in Task 12.
- [ ] **Step 2: Build.** Expected: 0 errors, 0 new warnings; all tests pass.
- [ ] **Step 3: Commit** `feat: run history page, list and side panel`.

### Task 9: Filters, the "More" menu, sorting, collapsing, tooltips

**Files:**
- Create: `src/WhoCarried/UI/HistoryFilters.cs`
- Modify: `src/WhoCarried/UI/HistoryPage.cs`, `src/WhoCarried/UI/RecapPanel.cs`

**Interfaces:**
- Produces:

```csharp
internal static class HistoryFilters
{
    /// The left of the filter row. onChange gets the filter after a click. Returns the row and, for the controller,
    /// its entries left to right with what each one does.
    public static (Control Row, IReadOnlyList<FilterEntry> Entries) Create(Kit k, HistoryView view, IReadOnlyList<Mate> mates,
        Action<HistoryFilter> onChange, Action<Control, string, string?> tip);
}
internal sealed record FilterEntry(Control Control, Action Press, Action<bool> Focus);

// RecapPanel: the tab stroke, shared
internal static void Paint(Control stroke, TextureRect brush, Vector2 size, bool animate, ref Tween? painting);
```

- Entries, left to right: All, Co-op, Solo · Victories, Defeats · the `played_with` label, the top three of `HistoryList.Mates`, "More …" · `clear` (only when `view.Filter.Any`).
- An entry is a flat button like a recap tab (`RecapPanel.Nav`): the word in 18 px semi-bold, faint when off and `RecapTheme.Text` when on, then its count in 14 px faint. Padding 9 px each side, gap 6 between word and count.
- The word is clipped at 88 px with "…". The count sits in a fixed 25 px slot, left-aligned. "More …" has no count slot.
- Count = `HistoryList.Count(view.Runs, filter after pressing it)`. Zero and not on → 40 % opacity and not clickable.
- A divider (1 × 22 px, 14 % white, 8 px margins) between the three groups.
- On: the gold brush stroke under the word, scaled to the entry's width less 4 px. It paints in only on the entry just pressed (0.28 s, ease-out quad): move `Nav`'s clip-and-tween into `RecapPanel.Paint` and use it in both places.
- The top three are `Mates(view.Runs).Take(3)` and never move. If `view.Filter.MateId` is someone else, the "More" entry shows that mate's name and count with the stroke; pressing it opens the menu.
- The menu: a `Kit.Tip`-style panel 280 wide under the "More" entry (clamped to the stage's right edge), a heading `everyone_else` with `history.players` at the right, then a `ScrollContainer` capped at 330 px listing the rest: name (clipped) and `HistoryText.Runs(count)`. The chosen one is gold; zero-count ones are dimmed. A click outside closes it; a click on an entry picks it and closes.
- With fewer than two runs, the left of the row is empty.
- Column headings Started, Floor and Asc. are buttons with "↕", or "▼"/"▲" in gold when active. Pressing the active one flips `view.Descending`; pressing another sets it with `Descending = true` and scrolls to the top.
- Group headings toggle `view.Collapsed`. The selection is not touched by collapsing. After a filter change, `view.Selected = HistoryList.Select(visible rows not collapsed, view.Selected)`.
- Tooltips: one `Kit.Tip` panel on the page (15.5 px semi-bold, a second line in 13.5 px muted), shown under the hovered control, centred, clamped to the stage, flipped above when it would leave the bottom. `tip(control, text, second)` connects `MouseEntered`/`MouseExited`. It shows only when the control's text is clipped (`Label.GetMinimumSize().X > Size.X` measured with `Kit.Measure`) or when `second != null` or the control isn't a `Label`. A teammate's name gets `second = history.tip.renamed` when `HistoryList.RenamedTo` isn't null.

- [ ] **Step 1: Build it.**
- [ ] **Step 2: Build; run all tests.** Expected: pass.
- [ ] **Step 3: Commit** `feat: run history filters, sorting and tooltips`.

### Task 10: Keys and controller on the page

**Files:**
- Modify: `src/WhoCarried/UI/HistoryPage.cs`

**Interfaces:**
- Consumes: `PadInput.Attach(Control root, Action<PadCommand>, Action?)` (Task 7), `FilterEntry` (Task 9), `PadHints`.
- Produces: `HistoryHandle.Command` does the following.

| Command | No filter focused | A filter focused |
|---|---|---|
| `Up` / `Down` | previous / next visible row; scrolls it into view | puts the focus mark away, then the same |
| `ScrollUp` / `ScrollDown` | scrolls the list one `PadTab.ScrollStep` | the same |
| `Save` (Confirm, Enter) | opens the selected run | presses the focused entry |
| `Close` (cancel, Escape) | `actions.Back` | closes the "More" menu if open, else puts the mark away |
| `TabPrevious` / `TabNext` | focuses the last / first enabled filter entry | moves to the previous / next enabled entry, wrapping |

- While the "More" menu is open, `TabPrevious`/`TabNext` and `Up`/`Down` move through its entries and `Save` picks one.
- The focus mark is `FilterEntry.Focus(true)`: a 1.5 px `RecapTheme.Gold` rounded outline around the entry.
- `HistoryPage.Create` calls `PadInput.Attach(root, Command, onMouseMode: put the mark away)`.
- Glyphs through `PadHints`: the shoulder buttons either side of the filter row (as `Nav` does), Confirm on the gold button, cancel beside `back_word`. The `↑ ↓ Enter` caps are `MouseOnly`.

- [ ] **Step 1: Implement.**
- [ ] **Step 2: Build; run all tests.** Expected: pass.
- [ ] **Step 3: Commit** `feat: keyboard and controller on the run history page`.

### Task 11: Wiring into the recap

**Files:**
- Modify: `src/WhoCarried/UI/RecapUi.cs`, `src/WhoCarried/UI/RecapPanel.cs`

**Interfaces:**
- Consumes: everything above; `Tracker.RunDir`, `Tracker.Runs`, `Tracker.Stats`, `Tracker.CurrentRun`, `GameReader.ReadRunInfo`, `GameReader.WithPowerIcons`, `GameReader.CharacterById`, `GameReader.CharacterIcon`, `GameSavedRuns`.
- Produces:

```csharp
/// What the recap's chrome shows beyond the view. All null for a recap opened the old way.
internal sealed record RecapChrome(Action? OnHistory = null, Action? OnLatest = null, string? Title = null, string? Note = null);

// RecapPanel.Create gains a last parameter:  RecapChrome? chrome = null
// RecapUi.ShowView gains two:                RecapChrome? chrome = null, DateTime? date = null

// RecapUi
public static void ShowHistory();
public static void OpenRun(RunEntry run);
```

`RecapPanel`:
- `chrome.OnHistory` → a `HewnStone.Slab` (`Palette.Plain`) reading `history.open`, placed after Export in `Nav` the way Export follows Copy (`PlaceSave`'s pattern, 16 px gap), with a shadow and `Lift`.
- `chrome.OnLatest` → a slab in the default (bronze) palette reading `history.latest`, between Export and "Run history".
- `chrome.Title` → the top bar's result label shows this text instead of `RecapTexts.Result(v).Text`, in the same colour.
- `chrome.Note` → a muted 15 px line under the tabs' rule, at x 40.

`RecapUi`:
- State: `static readonly HistoryView _history = new();`, `static string? _openRun` (the `Name` of the older run on screen, null for the latest), `static HistoryHandle? _page`.
- `Show()` passes `new RecapChrome(OnHistory: ShowHistory)`. With no current run it calls `ShowHistory()` instead of returning.
- `ShowHistory()`:
  1. Remember `_openRun`; `Hide()` the recap; build the page with `HistoryPage.Create` and add it to the layer.
  2. `_history.Latest` = the live run's folder name when a run is loaded, otherwise `Path.GetFileName(Tracker.Runs.Newest())`.
  3. `_history.Selected` = the run that was open, or the latest.
  4. Start the read (below) and `Refresh` when it's back.
  5. `actions.Back`: with a live run or an `_openRun`, reopen that recap; otherwise close. `BackIsClose` = no run loaded and no `_openRun`.
- The read: `Task.Run(() => RunLibrary.Read(Tracker.Runs))`, then back on the main thread with `Callable.From(...).CallDeferred()`. The result is cached in `_history.Runs`; on later opens the cached list shows at once and a fresh read replaces it. When a run is loaded, its entry is replaced by `RunLibrary.Entry(Tracker.RunDir, DateTime.UtcNow, Tracker.Stats, GameReader.ReadRunInfo(...), summary built in memory)` so a half-written file can't show as unreadable. A read that throws logs and leaves the cached list. `_history.Reading` is true only until the first read returns.
- `OpenRun(run)`:
  - `Unreadable` → nothing.
  - The live run (its `Name` is `Tracker.RunDir`'s folder name) → `Show()`.
  - Otherwise, if `Directory.Exists(run.Folder)` is false → show `history.gone` in the page's subtitle for four seconds and read again.
  - Otherwise `SavedRun.Load(run.Folder, run.HasSummary ? null : GameSavedRuns.Find(key), GameSavedRuns.Today, GameReader.BadgeText)`; icons as `Replay.cs` line 90; `new CardVisuals((_, id) => GameSavedRuns.CardModelFor(id))`; then `ShowView(view, icons, cards, new RecapChrome(ShowHistory, BackToLatest, title, note), saved.Started)` with `title = Loc.Text("WHO_CARRIED.history.title_old", result word, HistoryText.Day, HistoryText.Time)` and `note = history.note.no_summary` when `saved.DetailsMissing`. Set `_openRun`. It is not live: `_liveRun` stays null.
- `BackToLatest`: `_openRun = null`; `Show()` if a run is loaded, else open the newest folder as an older run without the "Back to latest run" button.
- `Hide()` also frees the page and sets `_openRun = null`, so the next open is the latest run. `Toggle()` closes the page if it's the thing open.
- `Export` uses the `date` given to `ShowView` for `SummaryCard.Create(view, icons, date)` and for the fallback file name.
- `Relayout()` (screen resized): rebuild the page from `_history` if the page is what's open; pass the same `chrome` and `date` back to `ShowView` for a recap.
- Every public entry point here catches, logs, and falls back to the plain recap (`Show()` with no chrome). After a failure in `ShowHistory`, a static flag makes the "Run history" button do nothing for the rest of the session.

- [ ] **Step 1: Implement `RecapChrome` in `RecapPanel`.**
- [ ] **Step 2: Implement `RecapUi`.**
- [ ] **Step 3: Build; run all tests.** Expected: pass.
- [ ] **Step 4: Commit** `feat: open run history and older runs from the recap`.

### Task 12: Preview screenshots, then the real game

**Ask the owner before each launch.** Check `tasklist` for `SlayTheSpire2.exe` first. A preview run launches the game, kills it at the end and overwrites the clipboard. Read the vault notes `STS2-Modding-Toolkit` and the memory note on preview timing before starting.

**Files:**
- Modify: `src/WhoCarried/UI/DevPreview.cs`

- [ ] **Step 1: Add a `history` value for `preview.flag`** (optionally `history zhs`). It builds about 46 `RunEntry` values in memory with made-up names, mirroring the mockup's data: the four base characters, one long name, one renamed teammate, one run with a character id the game doesn't have, one with `HasInfo = false`, one `Unreadable`, 40 teammates. Nothing is written to disk. It opens `HistoryPage.Create` on a `HistoryView` and saves, into the data folder:
  - `preview-history-1-list.png`
  - `preview-history-2-filtered.png` (Co-op + Victories + the top teammate)
  - `preview-history-3-more.png` (the menu open, a teammate from it chosen)
  - `preview-history-4-collapsed.png` (sorted by Floor, then back with two groups collapsed)
  - `preview-history-5-tooltip.png` (hovering the long name)
  - `preview-history-6-nodetails.png`, `-7-unreadable.png`, `-8-one.png`, `-9-none.png`
  - `preview-history-10-old-run.png` (the sample recap with `RecapChrome` set as for an older run)
  - Log lines with the filter counts shown and each filter entry's x position before and after the filter change (they must be equal).
- [ ] **Step 2: Run the preview in English.** Read every screenshot. Fix what's wrong: overlaps, clipped text, anything that moved. Compare with the mockup at the same states.
- [ ] **Step 3: Run it with `zhs`.** Check the column headings, the filter row at its longest, the panel's facts line, names under portraits and the dates.
- [ ] **Step 4: Run the existing `preview.flag` pad check.** `preview-12` to `preview-14` and their log lines must match what they were before Task 7.
- [ ] **Step 5: Commit** `feat: run history preview` (and any fixes as their own commits).
- [ ] **Step 6: With the owner, in the real game:** the spec's manual cases M1 to M12. Back up nothing and touch nothing in `runs\`; M12 only reads last-write times. Note in M1 whether a singleplayer run's player id equals `LocalPlayer` in `run.json` (the spec's open point); if it doesn't, nothing changes for the player, but record it in the spec.

### Task 13: Docs

**Files:**
- Modify: `README.md`, `CHANGELOG.md`, `docs/README.md`, `docs/design/specs/2026-11-11-run-history-design.md`

- [ ] **Step 1:** `README.md`: a short "Run history" paragraph, and `summary.json` in the data-folder paragraph. `CHANGELOG.md`: an entry for the next version. `docs/README.md`: list the spec and this plan. The spec: change "Draft for review" to what was built, and record anything Task 12 changed.
- [ ] **Step 2: Run all tests; build.** Expected: pass.
- [ ] **Step 3: Commit** `docs: run history`.

Releasing (version number, Workshop upload and note) is a separate step the owner starts; see the vault note `Who-Carried-Release-Workflow`.
