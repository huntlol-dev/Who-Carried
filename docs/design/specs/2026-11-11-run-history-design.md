# Run history

Date: 2026-11-11. Built on branch `feat/run-history`. Preview screenshots checked in English and Chinese on 2026-11-14, and played with in the owner's own games; changes from that pass are noted where they apply. Plan: [Run history](../plans/2026-11-11-run-history.md).

## Intent

The mod keeps the last 100 runs on disk (see [Keeping every run](2026-10-03-multiple-runs-design.md)) but only ever shows the current one. Players can't look at a run again once the next one starts.

**This change adds a page inside the recap window that lists the kept runs and opens any of them in the recap.** It's done when a player can open the recap, press "Run history", find last week's co-op run by who they played with, open it, and see the same recap they saw when it ended, including the decks.

It lives inside the recap window, not on the game's main menu, so a mod that overhauls the game's menus can't break it.

## Decisions

The owner made these during brainstorming, on a clickable mockup (`docs/mockups/run-history/ledger.html`, kept locally because it contains game art).

- **A list with a side panel** ("the ledger"). The list shows a lot per run; the side panel shows the selected run's damage ranking and the button that opens it.
- **A row shows:** when the run started, everyone who played (your character first), the result, floor, ascension, team damage, and who dealt the most damage.
- **Each teammate's name sits under their own portrait**, in fixed places, so it's clear who played what and rows with two, three or four players line up.
- **Filters look like the recap's own tabs** (plain words, the gold brush stroke under the chosen one), never outlined pills.
- **"Played with" shows the three teammates you've played with most**, and a scrollable "More" menu for everyone else.
- **Teammates are matched by the Steam ID the mod already saves.** No Steam lookups. A row keeps the name the player had at the time; the filter shows their latest name.
- **Nothing shifts.** Filter counts sit in a fixed-width slot. Long names are cut by width with "…", with the count still visible, and the full name shows on hover.
- **Date groups** are Today, Yesterday, Last 7 days, then calendar months. They collapse.
- **The view is remembered while the game is open:** filters, sorting, collapsed groups and scroll position. It resets when the game restarts.
- **A character whose mod is turned off shows "?"**; a card whose mod is off shows as a plain tile with its saved name.
- **No art is saved, only text.** Each run saves its decks, damage taken, healing and gold, about 5 KB a run.
- **No score, no rating, no weighting.** The page shows measured facts only.
- **Not in the panel:** a chart of the climb, awards, deaths. All were tried and removed.
- **Every run is listed**, including ones abandoned after a few floors.

Proposed here and built as proposed, for the owner to confirm (see [Open questions](#open-questions)): the controller buttons, what the hotkey does on the main menu, and using the game's own saved run for runs from before this version.

## What the player sees

Sizes below are the mockup's, on a 1440 × 810 layout. The recap is laid out at 1600 × 900 (`RecapPanel.DesignW`), so each one is multiplied by 10/9 when built, and scales with the screen as everything in the recap does. Colours and fonts are `RecapTheme`'s.

### Getting in and out

- **On the recap:** a "Run history" button right of Export, on every tab, in the same style as Export.
- **On the history page:** the header reads "Who Carried? · Run history" and "*N* runs kept on this PC" (or "Showing *n* of *N* runs" when filtered). The stone bar's key hint reads "Escape Back". A "Back to the recap" button sits at the right of the filter row.
- **Arriving:** the run you came from is selected and scrolled into view.
- **Opening a run:** Enter, a double-click, or the gold "Open this run's recap" button in the side panel.
- **An older run open in the recap:**
  - The title carries the result and the start, e.g. "Who Carried? · Defeat · Sat 7 Nov, 22:05".
  - A gold "Back to latest run" button sits left of "Run history".
  - The hotkey hint stays when there is room; it steps aside when the dated title fills the bar (Chinese).
  - Escape closes the recap. The next time the recap opens, it shows the latest run.
- **Escape on the history page** goes back to whatever was open before it: the latest run's recap, or the older run's.

### The filter row

Left to right:

1. **Who:** All, Co-op, Solo. One is always on.
2. **Result:** Victories, Defeats. Click to turn on, click again to turn off.
3. **Played with:** the three most-played-with teammates, then "More ▼".
4. "Clear filters", only while a filter is on.
5. The key hints (↑ ↓ choose, Enter open) and "Back to the recap". The hints step aside when the filters need the room (many teammates, long names); "Open this run's recap" shows Enter anyway.

Rules:

- The groups combine: Co-op + Victories + a teammate shows co-op wins with that teammate.
- **A choice that is off counts the runs you'd see if you clicked it**, given the other filters. A choice that is on counts the runs it is showing. A choice that would show nothing is dimmed and can't be clicked, so an empty result can't be reached. A plain "No runs match these filters" with a "Clear filters" button stays as a fallback.
- Choosing Solo clears the teammate. Choosing a teammate while Solo is on switches to All.
- A name is cut at 88 px (about nine Latin letters, about four Chinese characters). The count has a fixed 25 px slot (room for "100").
- The top three never change place. A teammate picked from "More" is shown on the "More" entry itself, with the brush stroke.
- The "More" menu is 320 px wide and fits its whole list, scrolling only past 440 px. It lists everyone outside the top three, most played with first, each with "*n* runs". A click anywhere else closes it.
- With one run or none there are no filters.

The brush stroke paints in from the left when a filter is chosen, the same way the recap's tabs do (`RecapPanel.Nav`: 0.28 s, ease-out).

### The list

Columns: **Started**, **Who played**, **Result**, **Floor**, **Asc.**, **Team damage**, **Most damage**.

- **Started:** the day ("Today", "Yesterday", or "Sat 7 Nov") over the time. (A gold "LATEST" tag was dropped in play-testing: the date already says it.)
- **Who played:** your character first (40 px), then each teammate as a 34 px portrait (the game's round top-bar character icon on a dark disc ringed in the player's colour; the select-screen picture in a coin for a modded character without one) with their name under it (14 px), each in a 60 px slot. A solo run shows your character and "Solo". Your own name is never shown.
- **Result:** Victory (gold), Defeat (red), or Unfinished (grey). The row's left edge has a short bar in the same colour.
- **Floor** and **Asc.** use the recap's stairs and flame icons.
- **Team damage:** everyone's damage dealt, added up.
- **Most damage:** the name and share of whoever dealt the most. A dash for a solo run, or when nobody dealt damage.

Sorting: every column but Who played and Result sorts. Team damage sorts by the total; Most damage by the top player's share, so the most one-sided carries come first. They're marked with ↕, and the active one shows ▼ or ▲; a second click flips it. Runs without a value (no ascension saved, solo for Most damage) always come last. The default is Started, newest first.

Groups: when sorted by Started, rows are grouped under Today, Yesterday, Last 7 days, then a heading per calendar month ("October"; with the year when it isn't this year). A heading shows its run count and a − or +, and a click collapses or opens it. Collapsing never changes the selection. Sorted by Floor or Asc. there are no groups.

Rows are 66 px tall. About nine fit under the header in a month with no headings.

A resumed run sorts by when it started, so the latest run isn't always the top row. Arriving on the page selects it wherever it is.

### The side panel

For the selected run:

- The full date ("Saturday 7 November"), then "Started 22:05 · 4 players" (or "solo"), plus "your latest run" where it applies.
- One line of facts: the result, floor, ascension, length, and team damage, with the recap's icons.
- **Damage dealt:** every player, most first: portrait, name in their colour, character under it, a bar, the number and the share.
- A note when the run has a character from a mod that's off, or when details are missing.
- The "Open this run's recap" button with its key.
- A footer: seed, game build, Who Carried? version, number of mods.

An arrow on the panel's edge points at the selected row. It hides when that row is collapsed away or scrolled out of sight.

### Names

- A row shows the name a player had in that run (`run.json`).
- The filter and the "More" menu show a player's name from their most recent run.
- A cut name shows in full in a tooltip on hover, in the recap's tip box (`Kit`'s, with `RecapTheme.Tip` and `TipEdge`). A name that fits shows no tooltip.
- An older name's tooltip adds "Now called *name*".
- The "?" portrait's tooltip says "This character's mod is turned off".

### Special cases

| Case | What the page shows |
|---|---|
| No runs yet | "No runs yet. Your runs are listed here once you've been in a fight. The last 100 are kept on this PC." No filters, no panel. The button reads "Close". |
| One run | The row, no filters, and a line: "This is your first run with run history. Later runs are added above it, newest first, and the last 100 are kept on this PC." |
| A character from a mod that's off | "?" in a grey ring. The saved character name is used in the panel. |
| `run.json` is missing | The numbers are all there. Portraits are blank grey circles ("Character not saved"). A player's name comes from another run with the same id; with none, "Unknown player". The panel says some details weren't saved. |
| `stats.dat` can't be read | A greyed row with the date and time from the folder's name and "This run can't be read". The panel says the file is damaged or incomplete and names the folder. It can't be opened. It counts in All only. |
| More than four players (a modded lobby) | A row has room for three teammates. Past that it shows the first two and a "+N" slot whose tooltip lists the rest. The side panel lists everyone and scrolls. |
| A run from before this version | See [Runs from before this version](#runs-from-before-this-version). |

The blank circle and the "?" are different on purpose: one icon, one meaning.

## What gets saved

Today a run folder holds `stats.dat`, `events.log` and `run.json`. The recap also needs things it reads from the running game and never saves: each player's deck, damage taken, healing, lowest HP, gold, and the run's floor, ascension and length. An older run has no running game to ask.

### summary.json

A new file in each run's folder.

| Field | What | From |
|---|---|---|
| `format` | `1` | constant |
| `finished`, `victory` | As in `stats.dat` | `RunStats` |
| `floor`, `act`, `ascension`, `seconds` | The run at a glance | `GameReader.Facts` |
| `players` | Per player, by id: | |
| · `damage` | Damage dealt | `RunStats` |
| · `taken`, `healed`, `lowestHp`, `lowestHpMax`, `gold` | What the Defense and Decks tabs show | `GameReader.Defense` |
| · `deck` | Each card: id, name, type, rarity, upgrade level | `GameReader.Decks` |

- **Written whenever `stats.dat` is saved**, and when the run ends. A run abandoned mid-way has its summary as of the last save.
- Written to a temporary file and renamed, like `run.json`.
- If it can't be written, the run carries on. It never affects counting.
- `run.json`'s `format` goes from 1 to 2: the folder has a new file.
- About 5 KB for a four-player run (about 120 cards). No images.

The summary repeats a little of `stats.dat` (the result, each player's damage) so the list can be drawn from `run.json` and `summary.json` alone, a few KB a run, without opening 100 stats files of 30 to 50 KB each. If the two disagree, `stats.dat` wins when the run is opened.

### Runs from before this version

Every run already on disk when this version arrives has no `summary.json`.

- **In the list:** the result, players, team damage and most damage come from `stats.dat` and `run.json`. The floor is the last fight's floor. Ascension and length show a dash.
- **Opened:** the recap is built from `stats.dat`. For the rest it tries the game's own saved run (`saves\history\<start time>.run`), which the replay tool already reads (`RunHistory.Parse`). If that file is found, decks, damage taken, healing, gold, ascension and length are all there. If not (an unfinished run, a file the game has cleared), those parts are empty and a note on the scoreboard's bottom line, after "Bonus damage is…", says "Decks, damage taken, healing and gold weren't saved for this run" (under the tabs it sat on the first card).

These runs leave as newer ones push them past the 100 limit.

## Reading the runs

- **Which runs:** every folder in `runs\` that's named like a run. No filtering by profile or Steam account.
- **You** are each run's own `localPlayer`. Teammates are that run's other players. If no player in the run has that id (to be checked for singleplayer, where the game may not use the Steam id), a run's only player is you, and otherwise the first player is.
- **Started** comes from the folder's name (local time), so nothing has to be opened to sort.
- **Latest** is the run played most recently (`RunFolders.Newest`). While a run is loaded, that's the live one.
- **Reading never writes.** Opening the page or an old run must not change any file in a run's folder, because the 100-run limit deletes by last-write time.
- **Speed:** folders are read on a background thread the first time the page opens. The list is kept for the session and a folder is read again only when its last-write time changes. The page shows when the read is done; with nothing to show after 150 ms it shows "Reading your runs…".

## Opening an older run

`RecapUi.ShowView` already draws a recap from a `RecapView` with no live run; the replay tool uses it. An older run is built the same way:

1. `stats.dat` gives the counts.
2. `run.json` gives the players (id, name, character, colour).
3. `summary.json` gives decks, damage taken, healing, lowest HP, gold and the run's facts, or the game's saved run does, or nothing does.
4. `RecapBuilder.Build` makes the view. Nothing in it changes.

Then:

- **Portraits:** looked up by character id (`GameReader.CharacterById`). Not found: the "?".
- **Cards:** looked up by card id. Found: drawn as today, with today's name. Not found: the plain text tile `CardVisuals` already falls back to, with the saved name, type and rarity.
- **Text:** damage sources, debuffs and fight names are in the language the run was played in (`run.json` says which). They aren't translated again.
- **Not live:** an older run's recap doesn't refresh.
- **Export and Copy** work, and the image carries the run's date, not today's.
- The latest run opens exactly as today: live while the run is loaded.

## Controller

The history page has no tabs, so the shoulder buttons are free.

- Up and down choose a row. Confirm opens it. Back goes back.
- The shoulder buttons step a focus mark along the filter row, the "More" menu's entries included. While the mark shows, Confirm switches that filter on or off; up or down puts the mark away and goes back to the rows. On the recap, X (the game's top-panel button) presses "Run history" and View / Select (its map button) presses "Back to latest run", each stone showing its button picture; in controller mode Copy to clipboard, which no pad button presses, steps aside so the stones fit (added 2026-11-14, after a pad run showed four stones with pictures running off the edge).
- Sorting and collapsing are mouse-only in this version.
- The button pictures come from the game, as the recap's do (`PadHints`).

## Text and Chinese

Every string below gets its `zhs.json` entry in the same change.

- Buttons and titles: Run history, Back to the recap, Back to latest run, Open this run's recap, Close, Clear filters, More, Back.
- Filters: All, Co-op, Solo, Victories, Defeats, Played with, Everyone else, *n* players, *n* run / *n* runs.
- Columns: Started, Who played, Result, Floor, Asc., Team damage, Most damage.
- Results: Victory, Defeat, Unfinished, Can't be read.
- Dates: Today, Yesterday, Last 7 days, the twelve months, the seven short and long weekday names, and a format string each for "Sat 7 Nov", "Saturday 7 November" and "October 2025", since Chinese orders them differently (11月7日 周六).
- Panel: Started *time*, *n* players, solo, your latest run, Damage dealt, the two notes, the footer's parts.
- The special-case lines and the three tooltips.

Month and weekday names are our own strings, not the system's, so they follow the game's language.

Widths are fixed in pixels, so Chinese can't push anything. What needs checking by eye, with `preview.flag` in `zhs`: the column headings, the filter row at its longest, the side panel's facts line, and teammate names under portraits.

## Code

**New**
- `Core/RunSummary.cs`: the `summary.json` record, saving and loading it. Plain C#.
- `Core/RunLibrary.cs`: reads `runs\` into a list of `RunEntry` (start, players, result, floor, ascension, length, damage per player, what's missing). Handles the missing and unreadable cases. Plain C#, tested against a temporary folder.
- `Core/HistoryList.cs`: everything the page decides without drawing. Filters, counts, the top three and the rest, matching by id and latest names, sorting, date groups, selection after a filter. Plain C#.
- `Core/SavedRun.cs`: builds a `RecapView` for an older run from its `stats.dat`, `run.json` and `summary.json`, or from the game's saved run when there's no summary. Plain C#.
- `Game/GameSavedRuns.cs`: finding the game's saved run and turning a card id into today's card. `Replay.cs` has both today; they move here and the replay tool calls them. (Replay itself keeps rebuilding from `events.log`; history reads `stats.dat`.)
- `UI/HistoryPage.cs`: the page. Uses `RecapTheme`, `HewnStone`, `GameArt` and the recap's tooltip.

**Changed**
- `Game/Tracker.cs`: writes `summary.json` wherever it saves `stats.dat`.
- `Core/RunInfo.cs`: `CurrentFormat` becomes 2.
- `UI/RecapPanel.cs`: the "Run history" button; for an older run, the title with its date and the "Back to latest run" button.
- `UI/RecapUi.cs`: opening the history page, opening an older run, going back, and remembering the page's state for the session.
- `UI/PadInput.cs`, `UI/PadHints.cs`: the history page's buttons.
- `UI/DevPreview.cs`: screenshots of the history page from made-up runs, in both languages: the full list, a filter on, the "More" menu open, each special case, and an older run open.
- `Localization/eng.json`, `zhs.json`.
- `README.md`, `CHANGELOG.md`. The Workshop note stays short and friendly.

## What can go wrong

| Case | What happens |
|---|---|
| `summary.json` is missing or unreadable | The run is treated as one from before this version. |
| `run.json` is missing | "Some details weren't saved", as above. |
| `stats.dat` is unreadable | "This run can't be read", as above. |
| A folder disappears while the page is open (the 100 limit, or the player deleting it) | Opening it says the run is no longer there and the list is read again. |
| The game's saved run is from a newer game version and doesn't parse | Treated as not found. |
| A player has the same Steam name as another | They're told apart by id. Both names show; the filter lists them separately. |
| Two Steam accounts play on one PC | Each run uses its own `localPlayer` as "you". The other account can show up under "Played with" if both were ever in one run. |
| Opening the page throws | The recap stays as it was, the error goes to the log, and the button does nothing more that session. The recap must never break because of history. |
| 100 runs from before this version | The first open reads 100 `stats.dat` files on the background thread. Later opens use the kept list. |

## Testing

**Unit tests**, in the existing runner:

- `RunSummaryTests`: round-trips; a missing or broken file gives nothing and doesn't throw.
- `RunLibraryTests`, against temporary folders: a full run; no `summary.json`; no `run.json` (names borrowed by id, else unknown); unreadable `stats.dat`; folders not named like runs are ignored; reading changes no file's last-write time.
- `HistoryListTests`:
  - Each filter and every combination's count; a zero count is marked unavailable; Solo clears the teammate.
  - Teammates ordered by runs together; the top three and the rest; a renamed player counts as one, under their latest name.
  - Sorting by each column in both directions; unreadable runs sort last.
  - Date groups on fixed dates, including the edges of "Last 7 days", a month boundary and a year boundary.
  - The selection stays through collapsing and moves to the first visible run when a filter hides it.
- `SavedRunTests`: a view from a full folder matches the view the live run produced; without a summary and without the game's file, decks and defense are empty and nothing throws.

### Manual test cases

The owner plays on the dev machine: check they aren't playing before deploying or launching, and never move, rename or delete run files.

| # | Steps | Expected |
|---|---|---|
| M1 | Deploy, start a run, play a fight, open the recap, press "Run history". | The page opens with this run selected. Older runs are listed with a dash for ascension. The run's folder has a `summary.json` with the deck. |
| M2 | Combine Co-op, Victories and a teammate; clear. | Counts match the rows. Nothing in the filter row moves. Dimmed choices can't be clicked. |
| M3 | Open "More", scroll, pick someone. | Their name shows on the "More" entry with the brush stroke. The top three haven't moved. |
| M4 | Sort by Floor twice, then Started. Collapse a month. | Order flips; groups come back; the selection stays. |
| M5 | Open an older finished run. | Its recap opens with every tab filled, decks included. The title has its date. Export saves an image with that date. |
| M6 | Press "Back to latest run"; open an older run and press Escape, then the hotkey. | Both end on the latest run, live. |
| M7 | Open a run played with a modded character, with that mod off. | "?" in the list and the recap; its cards are text tiles; nothing throws. |
| M8 | Go to an older run and back to history. | Filters, sorting, collapsed groups and scroll position are as left. After a restart they're reset. |
| M9 | Hover a cut name. | The full name shows. |
| M10 | Switch the game to Chinese and repeat M1 to M3. | Nothing overlaps or is cut mid-word; dates read correctly. |
| M11 | With a controller: choose, open, back, step through filters. | Each works and shows its button. |
| M12 | Finish the run from M1. Check the folder's last-write times before and after browsing history. | Browsing changed none of them. |

Not tested by hand: missing `run.json`, unreadable `stats.dat`, a folder vanishing while the page is open. The unit tests and the preview screenshots cover those.

## Open questions

How each was built. The owner confirms or changes them.

1. **The controller buttons** were built as proposed above, and the owner asked for the recap's two stones to get buttons too (X and View, 2026-11-14). A scripted pad pass (`preview.flag` "history eng pad" / "history zhs pad") checks them.
2. **The hotkey on the main menu** opens the history page, with "Close" for the button, so old runs can be looked at without starting one.
3. **The game's own saved run** is the fallback for runs from before this version. If it and `stats.dat` disagree, the result in `stats.dat` wins.
4. **Team damage** is kept as a column, and sorts (the owner asked for it, 2026-11-14), as does Most damage.

Decided during the build: a filter that is switched on shows the number of runs it is showing, as in the mockup. It doesn't show the count you'd get by switching it off. The other choices still show what clicking them would give.

## Out of scope

- A "keep" mark that protects a run from the 100 limit.
- A search box in the "More" menu.
- Sorting and collapsing on a controller.
- Deleting a run from the page.
- Comparing runs, or totals across runs (win rate, averages).
- Making `events.log` smaller.
- Saving art.
