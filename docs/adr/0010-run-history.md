# 10. The run history page

- Status: Accepted
- Date: 2026-11-21

## Context

Run history lists up to 100 runs and must stay responsive and stable while the live run keeps writing its files.

## Decision

Runs are read on a background thread and only the newest read is used. The live run comes from memory, not its half-written files. Nothing on the page moves when a filter, count or group changes, and whoever dealt the most always keeps a slot.

## Consequences

The page only draws and reports clicks; RecapUi owns its state.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static RowSlots Slots(RunEntry run)`** (`src/WhoCarried/Core/HistoryList.cs`)

  Teammates for a row: all of them up to three; past three, two shown and the rest hidden. Whoever dealt the most (`RunEntry.Top`) is never hidden: if they'd be past the shown two, they take the second slot. They are matched by position, since two players can be equal by value.

- **`internal static class HistoryFilters`** (`src/WhoCarried/UI/HistoryFilters.cs`)

  The left of the history page's filter row: who (All, Co-op, Solo), the result (Victories, Defeats), the three teammates you've played with most and "More …" for everyone else, then "Clear filters" while a filter is on. The entries look like the recap's tabs: a word, then its count in a fixed slot, and the gold brush stroke under the ones that are on. Nothing moves when a count or a choice changes: the top three are fixed, and a teammate picked from the "More" menu is shown on the "More" entry itself.

- **`internal static class HistoryPage`** (`src/WhoCarried/UI/HistoryPage.cs`)

  The run history page, in the recap's window: the stone bar with the title and the way back, the filter row, the list of kept runs (grouped by date when sorted by start) and the side panel for the chosen run, with an arrow on its edge pointing at that run's row. It only draws and reports clicks: RecapUi owns `HistoryView`, reads the runs and opens them.

- **`if (_view.Selected == null || filtered.All(r => r.Name != _view.Selected))`** (`src/WhoCarried/UI/HistoryPage.cs`)

  Only a filter moves the selection: a run hidden in a collapsed group stays chosen.

- **`Vector2 size = k.V(D(HistoryRows.ListWidth), D(40));`** (`src/WhoCarried/UI/HistoryPage.cs`)

  The same height open or shut, so collapsing a group never moves what's above it.

- **`private void FitKeys()`** (`src/WhoCarried/UI/HistoryPage.cs`)

  Hides the ↑ ↓ / Enter hints when the filters would run under them (many teammates, a long name, Chinese): the filters matter more, and "Open this run's recap" already shows Enter.

- **`private static Control WhoCell(Kit k, RunEntry run, IReadOnlyList<Mate> mates, Action<Control, string, stri...`** (`src/WhoCarried/UI/HistoryRows.cs`)

  Everyone in an equal slot: you first ("You", or "Solo" alone), then teammates, then "+N" past four players. All portraits are one size, so they share a centre line and the labels a baseline. Whoever dealt the most wears the crown; `HistoryList.Slots` makes sure they have a slot.

- **`WhoCarried.Core.RunHistory? gameRun = run.HasSummary ? null : GameSavedRuns.Find(RunKeyOf(run.Folder));`** (`src/WhoCarried/UI/RecapUi.cs`) · also a comment in the code

  The game's saved run is looked up here, on the main thread: its file list is cached without a lock.

- **`bool latest = live == null && run.Name == (_history.Latest ?? NewestName());`** (`src/WhoCarried/UI/RecapUi.cs`)

  With no run loaded, the newest folder is the latest run: open as an older run, it has no way back to itself. The last read says which that is; the folders are scanned here only before any read is back.

- **`private static void StartRead()`** (`src/WhoCarried/UI/RecapUi.cs`)

  Reads runs\ on a background thread and hands the list to the page on the main thread. Only the newest read's answer is used. A read that fails is logged and the kept list stays.

- **`string? live = LiveName();`** (`src/WhoCarried/UI/RecapUi.cs`) · also a comment in the code

  The run being played isn't read from its files: an open read can make its next save fail on Windows, and WithLiveRun adds it from memory.

- **`private static IReadOnlyList<RunEntry> WithLiveRun(IReadOnlyList<RunEntry> runs)`** (`src/WhoCarried/UI/RecapUi.cs`)

  The list with the run being played built from memory, not its files: a half-written file must not show it as unreadable. Left as read if that fails.

