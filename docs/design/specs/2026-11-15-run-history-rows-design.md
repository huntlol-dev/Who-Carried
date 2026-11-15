# Run history: tidier rows

Date: 2026-11-15. Built on branch `feat/history-rows` and checked in the preview the same day (English, Chinese, 1280 × 720, 2560 × 1080, and the controller pass); what that pass changed is under [What the preview changed](#what-the-preview-changed). Landed on `main` on 2026-11-15 for 2.1.0, which waits for one more feature. The look in a real game with the owner (a real co-op and solo run, the sort headings, a modded character) is still open. Plan: [Run history rows](../plans/2026-11-15-run-history-rows.md). Changes the list on the page that [Run history](2026-11-11-run-history-design.md) added in 2.0.0; where the two disagree about the list, this one wins.

## Intent

Run history shipped in 2.0.0. A professional designer (aurélien) and Reyzel looked at it on Discord and pointed at four things in the list that make it look unfinished:

1. **Who played is uneven.** Your portrait is 40 px and centred on the row; teammates are 34 px with a name under them, so they sit higher. Two sizes, two centre lines, and the gap after your portrait differs from the gap between teammates.
2. **Cut names touch.** A name fills its 60 px slot and the next slot starts 6 px later, so "Centurio.." runs into "Huntlol".
3. **Two columns read as one.** Team damage is right-aligned and Most damage, right beside it, is left-aligned. Only a gutter separates them.
4. **The sort mark is weak.** It's a 10 px "↕" font glyph at 55% strength beside 12 px capitals, and it sits low.

**This change redraws the list's rows and heading so every row follows one grid.** It's done when the preview's screenshots match the mockup, the preview's alignment checks all say PASS in English and Chinese, and the owner has looked at it in the game.

Nothing about what is saved, how runs are read, the filters, the side panel's content or the controller changes.

## Decisions

The owner made these on 2026-11-15, on a clickable mockup (`docs/mockups/run-history/ledger-v2.html`, kept locally because it contains game art; pictures beside it).

- **The Most damage column goes. A crown marks whoever dealt the most.** The crown sits on that player's portrait in the row. This was Reyzel's suggestion; the alternative (keep the column, move it next to Who played) was drawn and not chosen.
- **Sorting by top share goes with the column.** Started, Floor, Asc. and Team damage still sort.
- **The crown is always on a person, never on "+N".** In a lobby of more than four, whoever dealt the most always gets a slot of their own.
- **Portraits show the whole character icon and nothing else.** No award plaque, and not a zoomed-in piece of the scoreboard card's picture, which is hard to recognise at this size. The game's page already uses the round top-bar character icons and keeps doing so; only the first mockups got this wrong.
- **Names stay under portraits.** Removing them was suggested and turned down.
- **No "LATEST" tag** in the Started cell, as shipped.

## What the player sees

Sizes are the mockup's, on a 1440 × 810 layout, and are multiplied by 10/9 when built (`HistoryRows.D`), as in the first spec.

### The grid

The heading and every row share one grid, 904 px wide:

| | Started | Who played | Result | Floor | Asc. | Team damage |
|---|---|---|---|---|---|---|
| Width | 116 | 324 (what's left) | 92 | 64 | 64 | 124 |
| Aligned | left | left | left | right | right | right |

- 20 px padding left and right (was 16 and 14). 16 px between columns (was 10).
- Text columns are on the left and number columns on the right, so a right-aligned column never sits directly before a left-aligned one.
- **One left edge:** the heading's "Started", the group titles and the dates all start 20 px in.
- Rows are 72 px tall (was 66) and the heading is 32 px (was 30). About nine rows fit under the heading, one fewer than before.

### Who played

- Every player gets a **slot 72 px wide** with 12 px between slots. Four slots fill the column exactly.
- In a slot: a **36 px portrait**, 2 px, then a label (14 px text), all centred in the slot.
- So in every row all portraits share one centre line, all labels share one baseline, and every gap is the same.
- **Your slot comes first** and its label reads "You". In a solo run it reads "Solo" and is the only slot. "You" and "Solo" are in the muted grey; teammates' names are in the lighter name grey, as now.
- The first portrait's left edge is on the column's left edge, under the "W" of "Who played". (The slot itself starts 18 px further left; "You" and "Solo" are short enough not to show it.)
- A name wider than its slot is cut with "…" and shows in full on hover, as now. With 72 px slots and 12 px gaps, two cut names can't touch.
- **More than four players:** you, two teammates, then a "+N" circle whose tooltip lists the hidden names. The two teammates are the first two in the run's order, unless whoever dealt the most would be hidden; then that player takes the second teammate slot. The "+N" slot has an empty label line, so its circle is on the centre line too.

### The crown

- A small gold crown with a dark outline, 18 × 13 px, centred over the portrait with its top 5.5 px above the portrait's top.
- It marks the player who dealt the most damage in that run. **That is its only meaning anywhere in the mod.**
- Shown when the run has more than one player and somebody dealt damage (`RunEntry.Top`, unchanged). Never in a solo run. On a tie it goes to the first of the tied players in the run's order, as "Most damage" did.
- It can be on your own portrait.
- Hovering the crowned player's portrait or label shows their name (or "You") and, under it, "Most damage: 41% of the team's". On a renamed teammate this line replaces "Now called *name*" in the row; the side panel still shows that.
- **In the side panel** the same crown sits on the first-ranked portrait under "Damage dealt", under the same condition.
- The mod draws it, like its other marks. It is not badge art.

### Floor, Asc. and Team damage

- Floor and Asc. keep the stairs and flame icons. The icon sits in a fixed 22 px box and the number in a fixed 21 px slot, right-aligned, so the icons line up down the column whether the number has one digit or two.
- Team damage is the last column, right-aligned on the row's right padding.

### The heading and the sort mark

- Started, Floor, Asc. and Team damage sort. Who played and Result don't, and carry no mark.
- **The mark is drawn, not a font glyph:** 9 × 13 px (a little taller than the capitals), in the heading word's own colour at full strength, centred on the capitals' height, 6 px from the word.
  - Not the active sort: an arrow with a head at each end.
  - The active sort: the word and mark are gold, and the mark is one arrow, pointing down for highest or newest first and up for the reverse.
- On a left-aligned column the mark comes after the word. **On a right-aligned column it comes before the word**, so the word ends on the column's right edge.
- A right-aligned heading word ends exactly on the numbers' right edge: the letter-spacing after its last letter is taken back.
- Hover lights the word and its mark together. Clicking works as before: the active column flips, another column sorts highest or newest first from the top.

### Group titles

- A drawn chevron (10 px; pointing down when open, right when collapsed) replaces "−" and "+".
- Then the title in gold and the run count, as now, and a hairline from there to the row's right padding.
- 40 px tall, open or collapsed, so collapsing still moves nothing above it.

### Smaller changes

- The result bar at a row's left edge is 6 px in (was 4) and 16 px from the top and bottom.
- **A run that can't be read** shows its date and time in grey, then "This run can't be read" across the rest of the row. The five dashes go.
- The arrow on the side panel's edge keeps pointing at the middle of the selected row.

### What doesn't change

The stone bar, the filter row, the "More" menu, the key hints, date groups and collapsing, selection, opening a run, the tooltips' look, the side panel's content and layout (apart from the crown), every special case in the first spec's table, and everything the controller does.

## Strings

| Key | English | Chinese | |
|---|---|---|---|
| `WHO_CARRIED.history.you` | You | 你 | New: the label under your own portrait |
| `WHO_CARRIED.history.tip.most_damage` | Most damage: {0} of the team's | 伤害最高：占全队 {0} | New: `{0}` is the share, e.g. "41%" |
| `WHO_CARRIED.history.col.top` | | | Removed |

"Solo" under the portrait reuses `WHO_CARRIED.history.solo_row`.

## Code

- `Core/HistoryList`: `HistorySort.TopShare` is removed. `Slots` keeps its shape (`RowSlots(Shown, Hidden)`, teammates only) and gains the rule that the top dealer is never hidden.
- `UI/HistoryMarks` (new): the three drawn marks (sort, chevron, crown), as antialiased polygons scaled with the page.
- `UI/HistoryRows`: the grid's numbers, the Who played cell, the number cells, the unreadable row, the crown in the side panel.
- `UI/HistoryPage`: the heading (six columns, drawn marks, mark before the word on right-aligned columns), the group title, the list's top edge 2 px lower.
- `UI/DevPreview`: one sample run with six players whose top dealer is fifth, and the alignment checks below.
- The sort is remembered only while the game is open, so no saved setting refers to the removed sort.

## How it's checked

Unit tests (`HistoryListTests`):

- Up to three teammates: all shown, none hidden (as now).
- Five teammates, top dealer among the first two or yourself: the first two shown, three hidden (as now).
- Five teammates, top dealer fourth: shown are the first teammate and the top dealer; the hidden three don't include the top dealer and keep their order.
- Two players with identical names, ids and damage: the right one of the two is kept in a slot (matched by position, not by value).
- Sorting by Team damage still works; the top-share cases are gone.

The preview (`preview.flag` = `history`, then `history zhs`) logs PASS or FAIL for each of these, on every row that shows:

- All portraits in the row have the same centre height.
- The gaps between neighbouring slots are equal.
- All labels in the row have the same top and height.
- The first portrait's left edge is within 1 px of the "Who played" heading's left edge.
- Every crown is on a portrait, never on "+N", and a row has at most one.
- The six-player sample row shows its top dealer in a slot with the crown.

Then the screenshots are read against the mockup in both languages, on crops enlarged four times where it matters: the sort mark's height and middle against the capitals, the last letter of each right-aligned heading against the digits' right edge below it, the crown's sharpness, Chinese names under portraits, and the heading at its widest.

With the owner, in the game: a real co-op run and a real solo run in the list look right; clicking each of the four sorting headings twice works; hovering a crown shows the share; and a run with a modded character looks right (see below).

### Modded characters

How a portrait is chosen doesn't change; only its size (36 px for everyone) and the slot around it do. The crown sits on a holder around whatever portrait is drawn, so it works on all four kinds:

| The character | The portrait | Checked by |
|---|---|---|
| Has a round top-bar icon (base game, or a mod that provides one) | That icon on a dark disc ringed in the player's colour | Preview (base characters); the owner's game (a modded one) |
| Modded, no round icon | Its select-screen picture, shrunk to fit whole inside the coin (not cropped) | The owner's game only |
| Its mod is turned off | The grey "?" with its tooltip | Preview |
| Not saved (`run.json` missing) | The blank grey circle with its tooltip | Preview |

When a "?" or blank portrait belongs to the player who dealt the most, the crown still sits on it; the portrait keeps its own tooltip and the label under it carries the "Most damage" line.

The preview has no installed modded character, so the first two rows' modded cases are seen only in the owner's game. If a fallback picture is hard to read at 36 px, that is recorded here and decided separately, not changed in this work.

## What the preview changed

- **The crown sat on the row's top edge** at the mockup's 8 px lift, because the game's label line is taller than the mockup's. It is lifted 5.5 px, and the gap between portrait and label went from 4 px to 2.
- **Right-aligned headings overshot the digits** by about a pixel and a half with the full letter-spacing taken back. Half of it (0.8 px) puts the last letter on the digits' edge.
- **Group titles** had too much room between the title and its count; the extra spacers went.
- **The sort mark needed no nudge:** its middle is within a pixel of the capitals' middle. The drawn shapes are smooth at every size tried.
- **Chinese needed no width changes.** The Started column is the tightest: "11月13日 周五" ends a few pixels before the first portrait.
- Not seen in the preview: an installed modded character (see Modded characters).

## Risks and open points

- **Chinese heading widths** are unchecked until the `zhs` preview. If a heading plus its mark doesn't fit its column, the column widths move, not the text size.
- **The capitals' optical centre** against the mark can only be judged on a screenshot; the mark gets a small fixed nudge if it looks high or low.
- **The Workshop page and README** say the list can be sorted by "the biggest carry" and shows "who dealt the most". The README is corrected with this change. The Workshop description and its run history picture are corrected at the next release, which the owner starts.
- **A modded character without a round icon** is unchecked until the owner's game: its select-screen picture at 36 px may be hard to read.
- The version number is decided at release.
