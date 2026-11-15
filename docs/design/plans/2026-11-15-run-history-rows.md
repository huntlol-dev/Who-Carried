# Run history rows — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every row of the run history list follows one grid: equal portrait slots with "You" first, a crown on whoever dealt the most instead of a Most damage column, lined-up number columns, and a drawn sort mark.

**Architecture:** One rule moves into `Core/HistoryList` and is unit-tested (the top dealer is never hidden behind "+N"); `HistorySort.TopShare` is removed. A new `UI/HistoryMarks` draws the sort mark, the group chevron and the crown as antialiased polygons. `UI/HistoryRows` and `UI/HistoryPage` change their numbers and how they build a row, the heading and a group title. `UI/DevPreview` gains a six-player sample run and alignment checks that log PASS or FAIL.

**Tech Stack:** C# / .NET 9, Godot controls built in code (`Kit`, `RecapTheme`), `Polygon2D` and `Line2D` for the marks, the repo's console test runner.

**Spec:** [Run history: tidier rows](../specs/2026-11-15-run-history-rows-design.md). Read it first. The clickable mockup is `docs/mockups/run-history/ledger-v2.html` (local only, self-contained: open the file in a browser) with `ledger-v2-crown.png` and `ledger-v2-guides.png` beside it. Ignore the mockup's "Its own column" option: the crown was chosen. Where the spec and the mockup differ, the spec wins.

## Global constraints

- Work on a new branch `feat/history-rows` cut from `main`. Commit after each task as its steps say. Don't push. It lands on `main` by fast-forward, never a merge commit.
- `docs/releasing.md` has an uncommitted change of the owner's on `main`. Leave it alone: don't commit, stash or revert it.
- Build and test with `C:\Program Files\dotnet\dotnet.exe` (the x86 dotnet first on PATH can't see the .NET 9 SDK). In bash:
  - build: `"/c/Program Files/dotnet/dotnet.exe" build src/WhoCarried -c Release`
  - all tests: `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests`
  - some tests: add `-- <part of the test name>`, e.g. `-- RowSlots`
- `src/WhoCarried/Core` stays free of Godot and game types: the test project compiles it directly.
- **Every string change goes into `eng.json` and `zhs.json` in the same commit.** `LocalizationTests` fails otherwise. Task 2 does them all.
- Sizes in the spec and in this plan are the mockup's, on a 1440 × 810 layout. Convert with `HistoryRows.D(...)` and pass the result to `Kit`, as the existing code does.
- Nothing throws into the game: new callbacks go through the page's existing `Safe(...)`.
- **One icon, one meaning.** The crown means "dealt the most damage in this run" and nothing else. Don't reuse it, and don't use badge art for it.
- **The owner plays on this machine.** Don't deploy or launch the game before Task 7, which has its own rules. Never move, rename or delete a real run file.
- Tests and the preview use made-up names and ids only.
- Commit messages end with a `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>` paragraph.

## Review focus

1. **Two players who are equal by value.** `RunPlayer` is a record, so two players with the same id, name, character and damage compare equal. The top dealer must be matched by position (`ReferenceEquals` against `run.Top`), or the crown lands on two portraits. Task 1 tests `TopDealerIsMatchedByPositionNotValue`; Task 7's check counts crowns per row.
2. **The crown on "+N".** In a lobby of more than four, the top dealer may be fifth or sixth. They must take a slot; "+N" never carries a crown. Task 1 tests `TopDealerPastTheSlotsTakesTheLastOne`; Task 7 checks it on the six-player sample.
3. **A portrait that already has a tooltip** ("?" for a mod that's off, the blank "Character not saved"). When that player also dealt the most, hovering the portrait keeps its own tooltip and the label carries the "Most damage" line. Don't replace the portrait's tooltip.
4. **Nobody dealt damage, or a solo run.** `run.Top` is null: no crown anywhere, in the row or the side panel.
5. **Removing `HistorySort.TopShare` leaves no reference behind**, including the preview and the `switch` in `HistoryPage`. The build is the check.

## Files

| File | Change |
|---|---|
| `src/WhoCarried/Core/HistoryList.cs` | `Slots` keeps the top dealer in a slot; `TopShare` removed |
| `src/WhoCarried/UI/HistoryMarks.cs` | New: the sort mark, the chevron, the crown |
| `src/WhoCarried/UI/HistoryRows.cs` | The grid's numbers, Who played, number cells, the unreadable row, the crown in the side panel |
| `src/WhoCarried/UI/HistoryPage.cs` | Six columns, the drawn sort mark, the group title, the list 2 px lower |
| `src/WhoCarried/UI/DevPreview.cs` | A six-player sample run; alignment checks |
| `src/WhoCarried/Localization/eng.json`, `zhs.json` | Two new strings, one removed |
| `tests/WhoCarried.Tests/HistoryListTests.cs` | Slot rule tests; the top-share sort cases removed |
| `README.md`, `CHANGELOG.md`, `docs/README.md`, the spec | Docs |

---

### Task 1: The slot rule and the removed sort

**Files:**
- Modify: `src/WhoCarried/Core/HistoryList.cs`, `tests/WhoCarried.Tests/HistoryListTests.cs`

**Interfaces:**
- Consumes: `RunEntry.Players`, `RunEntry.Top` (`Players.MaxBy(p => p.Damage)` when there is more than one player and team damage is above 0; it returns one of the objects in `Players`).
- Produces: `HistoryList.Slots(run)` with the same `RowSlots(Shown, Hidden)` shape (teammates only, your own player never in it); `HistorySort { Started, Floor, Ascension, TeamDamage }`.

- [ ] **Step 1: Write the failing tests.** In `HistoryListTests.cs`, after `RowSlotsShowTwoAndACountPastThree`:

```csharp
    [Test]
    public static void TopDealerPastTheSlotsTakesTheLastOne()
    {
        var top = P("600", "Zed", 900);
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 100), P("2", "A", 200), P("3", "B", 300), P("4", "C", 250), top, P("7", "D", 50));
        var slots = HistoryList.Slots(run);
        Check.Equal("A,Zed", string.Join(",", slots.Shown.Select(p => p.Name)), "first teammate, then the top dealer");
        Check.Equal("B,C,D", string.Join(",", slots.Hidden.Select(p => p.Name)), "the rest, in order");
    }

    [Test]
    public static void TopDealerAlreadyInASlotChangesNothing()
    {
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 100), P("2", "A", 900), P("3", "B", 300), P("4", "C", 250), P("5", "D", 50));
        var slots = HistoryList.Slots(run);
        Check.Equal("A,B", string.Join(",", slots.Shown.Select(p => p.Name)), "shown");
        Check.Equal("C,D", string.Join(",", slots.Hidden.Select(p => p.Name)), "hidden");
    }

    [Test]
    public static void YouOnTopChangesNothing()
    {
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 999), P("2", "A", 200), P("3", "B", 300), P("4", "C", 250), P("5", "D", 50));
        Check.Equal("A,B", string.Join(",", HistoryList.Slots(run).Shown.Select(p => p.Name)), "shown");
    }

    [Test]
    public static void NobodyDealtDamageChangesNothing()
    {
        var run = Run("x", 1, RunResult.Defeat, P("1", "Me", 0), P("2", "A", 0), P("3", "B", 0), P("4", "C", 0), P("5", "D", 0));
        Check.Equal("A,B", string.Join(",", HistoryList.Slots(run).Shown.Select(p => p.Name)), "shown");
    }

    [Test]
    public static void TopDealerIsMatchedByPositionNotValue()
    {
        // Two players equal by value; the later one is not the top (MaxBy keeps the first of a tie).
        var run = Run("x", 1, RunResult.Victory, P("1", "Me", 100), P("2", "A", 200), P("9", "Twin", 900), P("4", "C", 250), P("9", "Twin", 900));
        var slots = HistoryList.Slots(run);
        Check.Equal(2, slots.Shown.Count, "shown");
        Check.Equal(2, slots.Hidden.Count, "hidden");
        Check.True(ReferenceEquals(slots.Shown[1], run.Players[2]), "the first twin is already in a slot and stays");
        Check.True(ReferenceEquals(slots.Hidden[1], run.Players[4]), "the second twin stays hidden");
    }
```

  If `P` in this file has no damage parameter with that shape, look at how `NoTopPlayerWhenNobodyDealtDamage` calls it (`P("1", "A", 0)`) and follow it.

- [ ] **Step 2: Run them.** `"/c/Program Files/dotnet/dotnet.exe" run --project tests/WhoCarried.Tests -- TopDealer`. Expected: `TopDealerPastTheSlotsTakesTheLastOne` fails (shown is "A,B"); the others pass or fail harmlessly.

- [ ] **Step 3: Change `Slots`.** Replace the method and its comment in `HistoryList.cs`:

```csharp
    /// <summary>
    /// Teammates for a row: all of them up to three; past three, two shown and the rest hidden. Whoever dealt the most
    /// (<see cref="RunEntry.Top"/>) is never hidden: if they'd be past the shown two, they take the second slot. They
    /// are matched by position, since two players can be equal by value.
    /// </summary>
    public static RowSlots Slots(RunEntry run)
    {
        var mates = run.Players.Skip(1).ToList();
        if (mates.Count <= TeammateSlots) return new RowSlots(mates, Array.Empty<RunPlayer>());
        var shown = Enumerable.Range(0, TeammateSlots - 1).ToList();
        int top = run.Top is RunPlayer best ? mates.FindIndex(m => ReferenceEquals(m, best)) : -1;
        if (top >= shown.Count) shown[^1] = top;
        return new RowSlots(
            shown.Select(i => mates[i]).ToList(),
            Enumerable.Range(0, mates.Count).Where(i => !shown.Contains(i)).Select(i => mates[i]).ToList());
    }
```

- [ ] **Step 4: Remove the top-share sort.** In `HistoryList.cs`: `public enum HistorySort { Started, Floor, Ascension, TeamDamage }`, delete the `HistorySort.TopShare => …` line in `Sort`, and change the method's comment to end "…ascension not saved) always come last." In the tests, rename `SortByTeamDamageAndTopShare` to `SortByTeamDamage` and delete its two `TopShare` checks.

- [ ] **Step 5: Run the history tests.** `-- HistoryList` won't match method names; run `-- RowSlots`, `-- TopDealer`, `-- Sort`. Expected: all pass. (The mod project doesn't build until Task 4 removes the page's use of `TopShare`; that's expected.)

- [ ] **Step 6: Commit** `feat: the top dealer always has a slot in a run history row`.

### Task 2: Strings

**Files:**
- Modify: `src/WhoCarried/Localization/eng.json`, `src/WhoCarried/Localization/zhs.json`

- [ ] **Step 1:** In both files, keeping the keys in alphabetical order:
  - Remove `WHO_CARRIED.history.col.top`.
  - Add `WHO_CARRIED.history.tip.most_damage`: `"Most damage: {0} of the team's"` / `"伤害最高：占全队 {0}"`.
  - Add `WHO_CARRIED.history.you`: `"You"` / `"你"`.
- [ ] **Step 2: Run** `-- Localization`. Expected: pass.
- [ ] **Step 3: Commit** `feat: run history strings for "You" and the crown`.

### Task 3: The drawn marks

**Files:**
- Create: `src/WhoCarried/UI/HistoryMarks.cs`

**Interfaces:**
- Produces: `HistoryMarks.Sort(k)` → `SortMarkView` (`Root`, `Show(SortMark, Color)`); `HistoryMarks.Chevron(k, open, color)` → `Control`; `HistoryMarks.Crown(k)` → `Control` named `"Crown"`.

- [ ] **Step 1: Write the file.**

```csharp
using Godot;

namespace WhoCarried.UI;

internal enum SortMark { Both, Down, Up }

/// <summary>A sorting heading's mark: one of three arrows, in one colour.</summary>
internal sealed class SortMarkView
{
    public Control Root { get; }
    private readonly Polygon2D[] _shapes;

    public SortMarkView(Control root, Polygon2D[] shapes)
    {
        Root = root;
        _shapes = shapes;
    }

    public void Show(SortMark mark, Color color)
    {
        for (int i = 0; i < _shapes.Length; i++)
        {
            _shapes[i].Visible = i == (int)mark;
            _shapes[i].Color = color;
        }
    }
}

/// <summary>
/// The run history page's drawn marks: the sort arrows, a group's chevron and the crown. Shapes, not font glyphs, so
/// their size and weight are ours. Points are in mockup px on the box named beside each shape.
/// </summary>
internal static class HistoryMarks
{
    private static float D(float mock) => HistoryRows.D(mock);

    // On a 9 x 13 box.
    private static readonly float[] Both = { 4.5f, 0, 9, 4.6f, 5.7f, 4.6f, 5.7f, 8.4f, 9, 8.4f, 4.5f, 13, 0, 8.4f, 3.3f, 8.4f, 3.3f, 4.6f, 0, 4.6f };
    private static readonly float[] Down = { 3.3f, 0, 5.7f, 0, 5.7f, 7.6f, 9, 7.6f, 4.5f, 13, 0, 7.6f, 3.3f, 7.6f };
    private static readonly float[] Up = { 4.5f, 0, 9, 5.4f, 5.7f, 5.4f, 5.7f, 13, 3.3f, 13, 3.3f, 5.4f, 0, 5.4f };
    // On a 10 x 10 box: pointing down (open) and right (collapsed).
    private static readonly float[] ChevronOpen = { 1.5f, 3, 5, 7, 8.5f, 3 };
    private static readonly float[] ChevronShut = { 3, 1.5f, 7, 5, 3, 8.5f };
    // On an 18 x 13 box.
    private static readonly float[] CrownShape = { 1.2f, 3.6f, 5.2f, 6.6f, 9, 1.2f, 12.8f, 6.6f, 16.8f, 3.6f, 15.3f, 11.8f, 2.7f, 11.8f };

    public const float SortWidth = 9, SortHeight = 13, ChevronSize = 10, CrownWidth = 18, CrownHeight = 13;

    public static SortMarkView Sort(Kit k)
    {
        Control root = Holder(k, SortWidth, SortHeight);
        var shapes = new[] { Fill(k, Both, Colors.White), Fill(k, Down, Colors.White), Fill(k, Up, Colors.White) };
        foreach (Polygon2D shape in shapes) root.AddChild(shape);
        var view = new SortMarkView(root, shapes);
        view.Show(SortMark.Both, RecapTheme.Muted);
        return view;
    }

    public static Control Chevron(Kit k, bool open, Color color)
    {
        Control root = Holder(k, ChevronSize, ChevronSize);
        root.AddChild(Stroke(k, open ? ChevronOpen : ChevronShut, color, 1.8f, closed: false));
        return root;
    }

    /// <summary>Gold with a dark edge. It means one thing: this player dealt the most damage in the run.</summary>
    public static Control Crown(Kit k)
    {
        Control root = Holder(k, CrownWidth, CrownHeight);
        root.Name = "Crown";
        root.AddChild(Fill(k, CrownShape, RecapTheme.Gold));
        root.AddChild(Stroke(k, CrownShape, RecapTheme.Plaque, 1.3f, closed: true));
        return root;
    }

    private static Control Holder(Kit k, float width, float height) => new()
    {
        CustomMinimumSize = k.V(D(width), D(height)),
        Size = k.V(D(width), D(height)),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private static Vector2[] Points(Kit k, float[] xy, bool closed)
    {
        var points = new List<Vector2>();
        for (int i = 0; i < xy.Length; i += 2) points.Add(k.V(D(xy[i]), D(xy[i + 1])));
        if (closed) points.Add(points[0]);
        return points.ToArray();
    }

    private static Polygon2D Fill(Kit k, float[] xy, Color color) => new()
    {
        Polygon = Points(k, xy, closed: false),
        Color = color,
        Antialiased = true,
    };

    private static Line2D Stroke(Kit k, float[] xy, Color color, float width, bool closed) => new()
    {
        Points = Points(k, xy, closed),
        DefaultColor = color,
        Width = k.U(D(width)),
        JointMode = Line2D.LineJointMode.Round,
        BeginCapMode = Line2D.LineCapMode.Round,
        EndCapMode = Line2D.LineCapMode.Round,
        Antialiased = true,
    };
}
```

- [ ] **Step 2:** Nothing builds against it yet. Commit with Task 4.

### Task 4: The grid and the heading

**Files:**
- Modify: `src/WhoCarried/UI/HistoryRows.cs`, `src/WhoCarried/UI/HistoryPage.cs`

- [ ] **Step 1: The grid's numbers.** In `HistoryRows.cs` replace the constants at the top:

```csharp
    public const float RowHeight = 72;   // mockup px, as every size here
    public const float HeadingHeight = 32;

    // The list's columns: Started, Who played, Result, Floor, Asc., Team damage. Text columns on the left, number
    // columns on the right. Who played takes what the others leave of the row: 324, four slots and three gaps.
    public const float ListWidth = 904, PadLeft = 20, PadRight = 20, ColumnGap = 16;
    private static readonly float[] Fixed = { 116, 0, 92, 64, 64, 124 };
    public const int Started = 0, Who = 1, Result = 2, Floor = 3, Asc = 4, Team = 5;

    /// <summary>Who played: every player in an equal slot, the portrait centred in it with the label under it.</summary>
    public const float SlotWidth = 72, SlotGap = 12, Face = 36;
```

  `ColumnWidth`, `ColumnX` and `Right` stay as they are (`Right` already names Floor, Asc and Team).

- [ ] **Step 2: The heading, in `HistoryPage.cs`.**
  - `HeadingCells = new Label[6]`.
  - `_sorters` becomes `List<(HistorySort Sort, Label Word, SortMarkView Mark)>`; update the field's comment ("…the word and its drawn mark").
  - The heading panel: `k.At(_heading, D(36), D(118), D(HistoryRows.ListWidth), D(HistoryRows.HeadingHeight));`
  - `columns` loses `"WHO_CARRIED.history.col.top"`. The `sort` switch loses the `HistoryRows.Top` line.
  - The non-sorting cell: `k.At(cell, D(HistoryRows.ColumnX(i)), 0, D(HistoryRows.ColumnWidth(i)), D(HistoryRows.HeadingHeight));`
  - The scroll starts 2 px lower: `k.At(_scroll, D(36), D(150), D(HistoryRows.ListWidth + 14), RecapPanel.DesignH - D(150));`

- [ ] **Step 3: `SortHeading` and `MarkSort`.** Replace both:

```csharp
        /// <summary>
        /// A sorting heading: the word and its drawn mark (two-headed, or one arrow in gold when it's the active sort).
        /// On a right-aligned column the mark comes first, so the word ends on the column's edge. Pressing the active
        /// one flips it; pressing another sorts by it, highest or newest first, from the top of the list.
        /// </summary>
        private Control SortHeading(Label word, HistorySort sort, bool right, int column)
        {
            Kit k = _k;
            var cell = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
            k.At(cell, D(HistoryRows.ColumnX(column)), 0, D(HistoryRows.ColumnWidth(column)), D(HistoryRows.HeadingHeight));
            HBoxContainer line = k.Row(D(6));
            line.Alignment = right ? BoxContainer.AlignmentMode.End : BoxContainer.AlignmentMode.Begin;
            line.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            // The tracking leaves a gap after the last letter; the line runs that far past the column so the letter
            // itself ends on the numbers' edge. Task 7 judges this on a screenshot.
            if (right) line.OffsetRight = k.F(D(1.6f));
            word.ClipText = false;
            word.HorizontalAlignment = HorizontalAlignment.Left;
            SortMarkView mark = HistoryMarks.Sort(k);
            if (right) line.AddChild(Kit.Center(mark.Root));
            line.AddChild(Kit.Center(word));
            if (!right) line.AddChild(Kit.Center(mark.Root));
            cell.AddChild(line);
            _sorters.Add((sort, word, mark));
            bool hovered = false;
            void Light()
            {
                if (_view.Sort == sort) return;
                Color color = hovered ? RecapTheme.Text : RecapTheme.Muted;
                word.AddThemeColorOverride("font_color", color);
                mark.Show(SortMark.Both, color);
            }
            cell.MouseEntered += () => { hovered = true; Light(); };
            cell.MouseExited += () => { hovered = false; Light(); };
            cell.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                cell.AcceptEvent();
                AfterClick("sorting run history", () =>
                {
                    if (_view.Sort == sort)
                    {
                        _view.Descending = !_view.Descending;
                    }
                    else
                    {
                        _view.Sort = sort;
                        _view.Descending = true;
                        _view.Scroll = 0;
                    }
                    Build();
                });
            };
            return cell;
        }

        /// <summary>Shows which column sorts the list and which way.</summary>
        private void MarkSort()
        {
            foreach ((HistorySort sort, Label word, SortMarkView mark) in _sorters)
            {
                bool active = _view.Sort == sort;
                Color color = active ? RecapTheme.Gold : RecapTheme.Muted;
                word.AddThemeColorOverride("font_color", color);
                mark.Show(active ? (_view.Descending ? SortMark.Down : SortMark.Up) : SortMark.Both, color);
            }
        }
```

  All headings are now the same grey when idle: change the heading cell's colour to `RecapTheme.Muted` for sorting ones and keep `RecapTheme.Faint` for Who played and Result, as now.

- [ ] **Step 4: `GroupHeading`.** Keep the method's panel, hover and click code; change its size and what it holds:

```csharp
            Vector2 size = k.V(D(HistoryRows.ListWidth), D(40));
```

  and replace the `line` block with:

```csharp
            HBoxContainer line = k.Row(D(8));
            line.AddChild(Kit.Center(HistoryMarks.Chevron(k, !shut, RecapTheme.Gold)));
            line.AddChild(Kit.Center(k.Text(HistoryText.Group(group, _today), D(14), RecapTheme.Gold, true, Ink.None, D(0.56f))));
            line.AddChild(k.Gap(D(2), 0));
            line.AddChild(Kit.Center(k.Text(HistoryText.Runs(count), D(13), RecapTheme.Faint)));
            line.AddChild(k.Gap(D(8), 0));
            var rule = new ColorRect
            {
                Color = RecapTheme.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            line.AddChild(rule);
            line.Position = k.V(D(HistoryRows.PadLeft), D(14));
            line.Size = k.V(D(HistoryRows.ListWidth - HistoryRows.PadLeft - HistoryRows.PadRight), D(21));
            heading.AddChild(line);
```

  Update the method's comment: "a chevron (down when open, right when collapsed), the group, how many runs it holds and a hairline". The preview finds a group's heading through `Ancestor<Panel>(word)`; the word is still a `Label` inside the panel, so that keeps working.

- [ ] **Step 5: One left edge.** In `Build`, the first-run line's inset becomes `k.Gap(D(HistoryRows.PadLeft), 0)` and its width `D(HistoryRows.ListWidth - HistoryRows.PadLeft - HistoryRows.PadRight)`.

- [ ] **Step 6:** The project still doesn't build (the row uses `Top`). Go on to Task 5; commit after it.

### Task 5: The row

**Files:**
- Modify: `src/WhoCarried/UI/HistoryRows.cs`

- [ ] **Step 1: `Row`.** Update its comment to "a 72 px band". Change these parts:

```csharp
        // The result's bar, 6 in and 16 from the top and bottom.
        row.AddChild(k.At(k.Swatch(new Color(barColor, 0.85f), D(3), D(RowHeight - 32), D(2)), D(6), D(16)));

        row.AddChild(Cell(k, Started, StartedCell(k, run, today, bad)));
        if (bad)
        {
            // One line across the rest of the row; no dashes.
            Label unreadable = T(k, Loc.Text("WHO_CARRIED.history.unreadable_row"), 15, RecapTheme.Faint);
            if (Italic() is Font italic) unreadable.AddThemeFontOverride("font", italic);
            HBoxContainer across = k.Row(0);
            across.Position = k.V(D(ColumnX(Who)), 0);
            across.Size = k.V(D(ListWidth - PadRight - ColumnX(Who)), D(RowHeight));
            unreadable.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            across.AddChild(Kit.Center(Clip(unreadable)));
            row.AddChild(across);
            return row;
        }

        // The first portrait, not its slot, starts on the column's edge.
        row.AddChild(Cell(k, Who, WhoCell(k, run, mates, tip), shift: -(SlotWidth - Face) / 2));
        row.AddChild(Cell(k, Result, T(k, ResultWord(run.Result), 16.5f, ResultColor(run.Result), bold: true)));
        row.AddChild(Cell(k, Floor, Number(k, GameArt.Floor, 21, run.Floor > 0 ? run.Floor.ToString(CultureInfo.InvariantCulture) : null), true));
        row.AddChild(Cell(k, Asc, Number(k, GameArt.Ascension, 20, run.Ascension?.ToString(CultureInfo.InvariantCulture)), true));
        Label team = T(k, Kit.Num(run.TeamDamage), 17, RecapTheme.Text, bold: true);
        team.Name = "Figure";
        row.AddChild(Cell(k, Team, team, true));
        return row;
```

  Delete `TopCell`. `Share` stays (the crown's tooltip and the side panel use it).

- [ ] **Step 2: `Cell` takes a shift.**

```csharp
    private static Control Cell(Kit k, int column, Control content, bool right = false, float shift = 0)
    {
        HBoxContainer cell = k.Row(0);
        cell.Position = k.V(D(ColumnX(column) + shift), 0);
        cell.Size = k.V(D(ColumnWidth(column) - shift), D(RowHeight));
```

  The rest of the method is unchanged.

- [ ] **Step 3: `StartedCell` starts on the padding edge.** Remove the 4 px inset: return `when` directly instead of wrapping it in `inset`, and delete the comment about the inset.

- [ ] **Step 4: `WhoCell`, `Slot` and two helpers.** Replace `WhoCell` and `Slot`:

```csharp
    /// <summary>
    /// Everyone in an equal slot: you first ("You", or "Solo" alone), then teammates, then "+N" past four players. All
    /// portraits are one size, so they share a centre line and the labels a baseline. Whoever dealt the most wears the
    /// crown; <see cref="HistoryList.Slots"/> makes sure they have a slot.
    /// </summary>
    private static Control WhoCell(Kit k, RunEntry run, IReadOnlyList<Mate> mates, Action<Control, string, string?> tip)
    {
        HBoxContainer who = k.Row(D(SlotGap));
        who.Name = "Who";
        if (run.Players.Count == 0) return who;
        RunPlayer? top = run.Top;
        string? Most(RunPlayer player) => ReferenceEquals(player, top)
            ? Loc.Text("WHO_CARRIED.history.tip.most_damage", Share(player.Damage, run.TeamDamage))
            : null;

        RunPlayer me = run.Players[0];
        string mine = Loc.Text(run.Solo ? "WHO_CARRIED.history.solo_row" : "WHO_CARRIED.history.you");
        who.AddChild(Kit.Center(PlayerSlot(k, run, me, mine, RecapTheme.Muted, Most(me), Most(me) != null, tip)));
        if (run.Solo) return who;

        RowSlots slots = HistoryList.Slots(run);
        foreach (RunPlayer mate in slots.Shown)
        {
            string name = HistoryText.Name(mate.Name);
            string? most = Most(mate);
            who.AddChild(Kit.Center(PlayerSlot(k, run, mate, name, NameGrey, most ?? Renamed(mates, mate), most != null, tip)));
        }
        if (slots.Hidden.Count > 0)
        {
            VBoxContainer slot = Slot(k);
            Panel more = Circle(k, Face, RecapTheme.Ink, RecapTheme.TipEdge);
            more.Name = "More";
            Label count = T(k, Loc.Text("WHO_CARRIED.history.more_players", slots.Hidden.Count.ToString(CultureInfo.InvariantCulture)), 14, RecapTheme.Text, bold: true);
            more.AddChild(Fill(count));
            slot.AddChild(Middle(Tipped(more, tip, string.Join(", ", slots.Hidden.Select(p => HistoryText.Name(p.Name))), null)));
            // An empty label line, so the circle sits on the portraits' centre line.
            slot.AddChild(T(k, " ", 14, NameGrey));
            who.AddChild(Kit.Center(slot));
        }
        return who;
    }

    /// <summary>One player's slot: the portrait (crowned if they dealt the most) and a label under it, cut with "…".</summary>
    private static Control PlayerSlot(Kit k, RunEntry run, RunPlayer player, string label, Color color, string? second, bool crowned,
                                      Action<Control, string, string?> tip)
    {
        VBoxContainer slot = Slot(k);
        Control face = Crowned(k, Portrait(k, player, run.HasInfo, Face, tip), Face, crowned);
        slot.AddChild(Middle(face));
        Label text = Clip(T(k, label, 14, color), HorizontalAlignment.Center);
        slot.AddChild(Tipped(text, tip, label, second));
        return slot;
    }

    /// <summary>A portrait in a holder its own size, with the crown over its top edge when asked for.</summary>
    private static Control Crowned(Kit k, Control portrait, float size, bool crowned)
    {
        var holder = new Control
        {
            Name = "Face",
            CustomMinimumSize = k.V(D(size), D(size)),
            Size = k.V(D(size), D(size)),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        holder.AddChild(portrait);
        if (crowned) holder.AddChild(k.At(HistoryMarks.Crown(k), D(size / 2 - HistoryMarks.CrownWidth / 2), D(-8)));
        return holder;
    }

    private static VBoxContainer Slot(Kit k)
    {
        VBoxContainer slot = k.Column(D(4));
        slot.CustomMinimumSize = new Vector2(k.U(D(SlotWidth)), 0);
        return slot;
    }
```

  Notes for the implementer:
  - The label's tooltip carries the "Most damage" line for a crowned player (a tooltip with a second line always shows; one without shows only when the name is cut, so "You" stays quiet otherwise).
  - The portrait keeps whatever tooltip `Portrait` gave it ("?" and the blank circle). Don't add one to the holder.
  - If `Clip`'s label doesn't shrink inside the slot (a `VBoxContainer` child is as wide as the widest child's minimum), set `text.CustomMinimumSize = new Vector2(k.U(D(SlotWidth)), 0)` and `text.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter`. Task 7's long-name step shows whether it's needed.

- [ ] **Step 5: `Number` keeps its icon and its figure in fixed boxes.**

```csharp
    /// <summary>
    /// A Floor or Asc. figure: the top bar's icon in a fixed box and the number in a fixed slot, so the icons line up
    /// down the column whatever the number; a dash when it isn't known.
    /// </summary>
    private static Control Number(Kit k, string icon, float iconSize, string? value)
    {
        HBoxContainer number = k.Row(D(6));
        number.Alignment = BoxContainer.AlignmentMode.End;
        if (value != null && GameArt.Get(icon) is Texture2D art)
        {
            var box = new CenterContainer { CustomMinimumSize = k.V(D(22), D(22)), MouseFilter = Control.MouseFilterEnum.Ignore };
            box.AddChild(k.Pic(art, D(iconSize), D(iconSize)));
            number.AddChild(Kit.Center(box));
        }
        Label figure = T(k, value ?? "—", 17, RecapTheme.Text, bold: true);
        figure.Name = "Figure";
        figure.CustomMinimumSize = new Vector2(k.U(D(21)), 0);
        figure.HorizontalAlignment = HorizontalAlignment.Right;
        number.AddChild(Kit.Center(figure));
        return number;
    }
```

- [ ] **Step 6: The crown in the side panel.** In `Rank`, replace the portrait line:

```csharp
        line.AddChild(Kit.Center(Crowned(k, Portrait(k, player, run.HasInfo, 36, tip), 36, rank == 1 && ReferenceEquals(player, run.Top))));
```

- [ ] **Step 7: Update the class comment** at the top of `HistoryRows.cs` if it names sizes, and the `Portrait` comment stays.

- [ ] **Step 8: Build and run all tests.** Expected: the build succeeds with no reference to `TopShare`, `HistoryRows.Top` or `col.top` left (`grep -rn "TopShare\|col\.top\|HistoryRows\.Top" src tests` prints nothing); all tests pass.

- [ ] **Step 9: Commit** `feat: run history rows on one grid, with a crown for most damage` (Tasks 3 to 5 together).

### Task 6: The preview's sample and checks

**Files:**
- Modify: `src/WhoCarried/UI/DevPreview.cs`

- [ ] **Step 1: A six-player run.** In `HistoryRuns`, add one run in date order, three days before the sample's "today", following the neighbouring `Add(...)` calls' shape:

```csharp
        Add(3, "21:17", 'D', 8, "0:19:26", 10, new[] { ("Mika", 'g'), ("Centurion_X", 'r'), ("Jo", 'p'), ("Sam", 'o'), ("Ash", 'r'), ("Pim", 'g') },
            new[] { 610, 940, 702, 655, 1188, 590 });
```

  Ash is fifth and dealt the most. Update the method's comment (one more run, a six-player lobby). The logged run and filter counts go up by one; if a check compares them with fixed numbers, update those numbers.

- [ ] **Step 2: The alignment checks.** Add this method and call it right after `Shot("preview-history-1-list.png")`, and again after the list is sorted by Floor:

```csharp
    /// <summary>
    /// The rows' grid, on every row that shows: portraits on one centre line, equal gaps between slots, labels on one
    /// line, the first portrait under the "Who played" heading, and at most one crown, always on a portrait.
    /// </summary>
    private static void CheckHistoryRows(Control page, string when)
    {
        int rows = 0, failed = 0;
        void Fail(string what)
        {
            failed++;
            Tracker.Note($"history preview: rows {when}: {what} FAIL");
        }
        Label? heading = Descendants<Label>(page)
            .FirstOrDefault(l => string.Equals(l.Text, Loc.Text("WHO_CARRIED.history.col.who"), StringComparison.OrdinalIgnoreCase));
        foreach (HBoxContainer who in Descendants<HBoxContainer>(page).Where(h => h.Name.ToString() == "Who" && h.IsVisibleInTree()))
        {
            rows++;
            List<Control> slots = who.GetChildren().OfType<Control>().ToList();
            List<Control> faces = Descendants<Control>(who).Where(c => c.Name.ToString() is "Face" or "More").ToList();
            if (faces.Count == 0) continue;
            float centre = faces[0].GetGlobalRect().GetCenter().Y;
            if (faces.Any(f => Math.Abs(f.GetGlobalRect().GetCenter().Y - centre) > 0.5f)) Fail("portraits aren't on one centre line");
            if (faces.Any(f => Math.Abs(f.Size.X - faces[0].Size.X) > 0.5f)) Fail("portraits aren't one size");
            for (int i = 2; i < slots.Count; i++)
            {
                float gap = slots[i].GlobalPosition.X - slots[i - 1].GetGlobalRect().End.X;
                float first = slots[1].GlobalPosition.X - slots[0].GetGlobalRect().End.X;
                if (Math.Abs(gap - first) > 0.5f) Fail($"gap {i} is {gap:0.#}, the first is {first:0.#}");
            }
            List<Label> labels = slots.Select(s => s.GetChildren().OfType<Label>().FirstOrDefault()).Where(l => l != null).Select(l => l!).ToList();
            if (labels.Any(l => Math.Abs(l.GlobalPosition.Y - labels[0].GlobalPosition.Y) > 0.5f)) Fail("labels aren't on one line");
            if (heading != null && Math.Abs(faces[0].GlobalPosition.X - heading.GlobalPosition.X) > 1f)
                Fail($"the first portrait is at {faces[0].GlobalPosition.X:0.#}, the heading at {heading.GlobalPosition.X:0.#}");
            List<Control> crowns = Descendants<Control>(who).Where(c => c.Name.ToString() == "Crown").ToList();
            if (crowns.Count > 1) Fail($"{crowns.Count} crowns in one row");
            if (crowns.Any(c => c.GetParent().Name.ToString() != "Face")) Fail("a crown that isn't on a portrait");
        }
        Tracker.Note($"history preview: rows {when}: {rows} rows checked, {failed} problems {(rows > 0 && failed == 0 ? "PASS" : "FAIL")}");
    }
```

  `Descendants<T>` and `Tracker.Note` are the helpers the history check already uses.

- [ ] **Step 3: The six-player row.** After the first screenshot, find the row whose slots hold a `More` circle, and log PASS when it has exactly one `Crown`, that crown's slot label reads "Ash", and no label in the row reads "Sam" (Sam gave up the slot):

```csharp
            HBoxContainer? crowded = Descendants<HBoxContainer>(page.Root)
                .FirstOrDefault(h => h.Name.ToString() == "Who" && Descendants<Control>(h).Any(c => c.Name.ToString() == "More"));
            List<string> shownNames = crowded == null ? new() : Descendants<Label>(crowded).Select(l => l.Text).ToList();
            Control? crown = crowded == null ? null : Descendants<Control>(crowded).FirstOrDefault(c => c.Name.ToString() == "Crown");
            string? crownedName = crown?.GetParent().GetParent().GetChildren().OfType<Label>().FirstOrDefault()?.Text;
            Tracker.Note($"history preview: six players: shown [{string.Join(", ", shownNames)}], crown on {crownedName ?? "nobody"} " +
                         $"({(crownedName == "Ash" && !shownNames.Contains("Sam") ? "PASS" : "FAIL")})");
```

- [ ] **Step 4: The hover step.** Step 5 of the existing check hovers the long name's label. It still finds it (the label is a `Label` with that text inside the scroll). Add, after it, a hover on the crowned label of the first row and a screenshot `preview-history-5b-crown.png`: find the first visible `Crown`, take its slot's `Label`, emit `MouseEntered` twice as the long-name step does, shoot, emit `MouseExited`.

- [ ] **Step 5: Build.** Expected: succeeds.

- [ ] **Step 6: Commit** `chore: run history preview checks the rows' grid`.

### Task 7: Preview screenshots, then the real game

**Ask the owner before each launch.** Check `tasklist` for `SlayTheSpire2.exe` first; if the owner is playing, stop and wait. A preview run launches the game, kills it at the end and overwrites the clipboard. Read the vault note `STS2-Modding-Toolkit` and the memory notes on preview timing and on the owner playing on this machine before starting. Deploy and run the way Task 12 of the [run history plan](2026-11-11-run-history.md) did: `preview.flag` set to `history`, launch through Steam, wait for `history preview done` in `mod.log` (not `events.log`).

- [ ] **Step 1: Run the preview in English.** In `mod.log`, every `rows …` line and the `six players` line must say PASS, and the lines that said PASS before this change still do. Then read every screenshot against `ledger-v2-crown.png`.
- [ ] **Step 2: Judge what the checks can't, on crops enlarged four times** (crop the screenshot; don't trust the full-size view):
  - **The sort mark against the capitals:** its middle is level with the capitals' middle, and it is a little taller than them. If it sits high or low, nudge `mark.Root` by a fixed amount in `SortHeading` and note the value in the spec.
  - **Right-aligned headings:** the last letter of "Floor", "Asc." and "Team damage" ends on the same pixel column as the digits below. If the letter ends short by the tracking, the font adds no trailing gap: remove the `line.OffsetRight` line. Note the outcome in the spec.
  - **The crown:** sharp, centred over the portrait, not touching the row above, readable at 1920 × 1080.
  - **Antialiasing:** the marks' edges are smooth. If `Polygon2D.Antialiased` draws a visible seam or hard edge at this size, say so and stop; the fallback (rasterising to a texture, as `TopBarButton` does) is a change to agree with the owner, not to slip in.
- [ ] **Step 3: Run it with `history zhs`.** Check: every heading with its mark fits its column; "你" and Chinese names under the portraits; the crown tooltip's line; the group titles. If a heading doesn't fit, move column widths (keep the total at 904 and the Who played column at 324), not the text size, and note it in the spec.
- [ ] **Step 4: Run it at a small and a wide window** (`history eng 1280x720`, `history eng 2560x1080`), as the 2.0.0 check did. The row checks must say PASS at each.
- [ ] **Step 5: Run the pad check** (`history pad`). Its PASS lines must be what they were before.
- [ ] **Step 6: Commit** any fixes as their own commits.
- [ ] **Step 7: With the owner, in the real game** (they play; only what the check needs):
  - Run history opens; a real co-op run and a real solo run look right; the crown is on the right player (compare with the side panel's ranking).
  - Each of the four sorting headings, clicked twice: the list reorders and the mark flips.
  - Hovering a crowned portrait's label shows the share.
  - A collapsed and reopened group.
  - **A modded character.** The preview's sample has no installed modded character, so this is the only check of one. Find a real run of the owner's with a modded character (or have them start one and play a single fight, since stats only save at a fight's end). Look at its row and the side panel: the portrait is the same size and on the same line as the others, whole and recognisable (its own round icon, or its select-screen picture shrunk to fit the coin), and the crown sits on it correctly if that player dealt the most. If the fallback picture is too hard to read at 36 px, note it in the spec and ask the owner; don't change how portraits are chosen in this work.

### Task 8: Docs

**Files:**
- Modify: `README.md`, `CHANGELOG.md`, `docs/README.md`, `docs/design/specs/2026-11-15-run-history-rows-design.md`

- [ ] **Step 1: `README.md`.** The Run history paragraph says "team damage and who dealt the most" and "sort by start, floor, ascension, team damage or the biggest carry". Change it to say a crown marks whoever dealt the most, and that the list sorts by start, floor, ascension or team damage.
- [ ] **Step 2: `CHANGELOG.md`.** Add an `## [Unreleased]` section above 2.0.0, in the file's plain style:

```markdown
## [Unreleased]

### Changed

- **Run history's list is tidier.** Everyone who played has the same size portrait in an evenly spaced slot, with yours first, marked "You". A crown marks whoever dealt the most damage; hover it for their share. The numbers line up, and the headings you can sort by have a clearer arrow. In a lobby of more than four, the top damage dealer is always shown.

### Removed

- The "Most damage" column, and sorting the list by it. The crown and the side panel show the same thing.
```

- [ ] **Step 3: `docs/README.md`.** Add a row to the table: this spec, this plan, "The run history list on one grid: equal portrait slots, a crown for most damage, a drawn sort mark".
- [ ] **Step 4: The spec.** Change "Not built yet" to what was built and when, and record what Task 7 changed (the mark's nudge, the heading offset, any Chinese column widths).
- [ ] **Step 5: Run all tests; build.** Expected: pass.
- [ ] **Step 6: Commit** `docs: run history rows`.

Releasing is a separate step the owner starts; see the vault note `Who-Carried-Release-Workflow`. At that release the Workshop description's "sort by … the biggest carry" wording and the run history gallery picture need the same correction, and the change note must be short and friendly.
