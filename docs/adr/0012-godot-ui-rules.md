# 12. Working with Godot's UI

- Status: Accepted
- Date: 2026-11-21

## Context

Godot's layout learns sizes late, substitute fonts widen words after the first measure, controls freed inside their own signals crash, and a mouse filter of Stop swallows the wheel.

## Decision

Place by hand where a size is needed before layout, re-fit when a minimum size changes, defer rebuilds until the click is over, use Pass inside scroll areas, and build optional nodes only when they're shown.

## Consequences

The recurring patterns below apply to any new UI.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`float width = Kit.Measure(_plaqueText) + 2 * _k.U(_em * 0.9f) + 2 * _k.U(Math.Max(1.2f, _em * 0.12f));`** (`src/WhoCarried/UI/CardFace.cs`) · also a comment in the code

  Centred by hand: a container only learns its size after layout, too late for the first frame.

- **`float height = _k.U(_em) + 2 * _k.U(_em * TallyPadY);`** (`src/WhoCarried/UI/CardFace.cs`) · also a comment in the code

  Placed by hand, like the plaque. The icon is its tallest part, so its height is known before layout.

- **`var tree = (SceneTree)Engine.GetMainLoop();`** (`src/WhoCarried/UI/DevPreview.cs`) · also a comment in the code

  ShowView attaches its first CanvasLayer deferred, so the panel may not have a tree until the next frame.

- **`private static StyleBox Box(Kit k, Color tint, HewnStoneArt.Palette palette)`** (`src/WhoCarried/UI/HewnStone.cs`) · also a comment in the code

  The stone as a style box. TextureMargin is in texture pixels and must not be scaled — that is the whole point of a nine-slice, and dropping it is what made the old buttons stretch. ContentMargin is on screen, so it is.

- **`ExpandIcon = false,`** (`src/WhoCarried/UI/HewnStone.cs`) · also a comment in the code

  Nothing is in the icon slot in mouse mode; PadHints puts the controller glyph there. Pinning its width is what stops it inflating the button's height, the defect the old Save image button had. The IconMaxWidth property isn't on this Godot binding, but its theme constant is — and ExpandIcon, the other way round, reserves the space and then draws the glyph into nothing.

- **`void Choose(HistoryFilter next, string? on)`** (`src/WhoCarried/UI/HistoryFilters.cs`) · also a comment in the code

  Rebuilding the row happens after the click is over, never inside the button's own signal.

- **`void Fit()`** (`src/WhoCarried/UI/HistoryFilters.cs`) · also a comment in the code

  Sized once it's in the tree (the fonts only measure there): the whole list, scrolling past 440 px.

- **`_stage.AddChild(_arrow);`** (`src/WhoCarried/UI/HistoryPage.cs`) · also a comment in the code

  It stays on the stage for the page's life (so it's freed with it) and is moved above each new panel.

- **`var heading = new Panel { MouseFilter = Control.MouseFilterEnum.Pass, SizeFlagsHorizontal = Control.SizeFla...`** (`src/WhoCarried/UI/HistoryPage.cs`) · also a comment in the code

  Pass, not Stop, so the mouse wheel still reaches the list.

- **`private void AfterClick(string what, Action action) => Callable.From(()`** (`src/WhoCarried/UI/HistoryPage.cs`) · also a comment in the code

  Runs a change after the click that asked for it is over, so no control is freed inside its own signal.

- **`MouseFilter = Control.MouseFilterEnum.Pass,`** (`src/WhoCarried/UI/HistoryRows.cs`) · also a comment in the code

  Pass, not Stop: the wheel has to reach the list's ScrollContainer through the row.

- **`internal sealed class Kit`** (`src/WhoCarried/UI/Kit.cs`)

  Builds the recap's controls at one scale. Layout is written in "design pixels" (the 1600×900 mockups); the kit multiplies them by `S`, so a bigger screen gets bigger, still-sharp text rather than a stretched image. Every size a kit method takes is in design pixels.

- **`var rect = new TextureRect`** (`src/WhoCarried/UI/Kit.cs`) · also a comment in the code

  Ignore the texture's own size before sizing: otherwise the rect can't be made smaller than the texture.

- **`internal sealed class Live`** (`src/WhoCarried/UI/Live.cs`)

  Keeps an open recap in step with the run. Widgets register how to update themselves; each refresh hands them the newest view. Nothing is rebuilt: numbers count to their new values, bars slide, rows appear and reorder.

- **`button.MinimumSizeChanged += () => Fit(button);`** (`src/WhoCarried/UI/PadHints.cs`) · also a comment in the code

  The fonts only measure once the stone is in the tree, so it's fitted again whenever its size need changes.

- **`if (!_iconCaps.TryGetValue(button, out int cap)) _iconCaps[button] = cap = button.GetThemeConstant("icon_ma...`** (`src/WhoCarried/UI/PadHints.cs`)

  The slab caps a glyph's width (icon_max_width), but a large glyph (Y, View) still stood taller than the words and pushed the stone's height up. The cap is narrowed until the stone keeps its own height.

- **`private void Fit(Button button)`** (`src/WhoCarried/UI/PadHints.cs`) · also a comment in the code

  Keeps a stone at its own height with a glyph in it: a large glyph (Y, View) stood taller than the words and pushed the height up, so its width cap is narrowed until it doesn't. The width is re-fitted (a slab's width is pinned to its words, and ExpandIcon would scale a late glyph to nothing); the height goes back to the slab's own once a glyph leaves, so switching to the mouse and back never leaves a stone taller.

- **`Callable.From(Grab).CallDeferred(); // the panel's layer can still be on its way into the tree`** (`src/WhoCarried/UI/PadInput.cs`) · also a comment in the code

  the panel's layer can still be on its way into the tree

- **`copy.CustomMinimumSize = new Vector2(Math.Max(copy.CustomMinimumSize.X, copy.Size.X), copy.CustomMinimumSiz...`** (`src/WhoCarried/UI/RecapPanel.cs`) · also a comment in the code

  Hold the width the slab has now before its word changes: a substitute font (Chinese) can widen the label after HoldWidth's first measure, and the shorter "Copied" would drop the slab back to that narrower hold, moving Export as image left while it shows.

- **`HBoxContainer title = k.Row(0);`** (`src/WhoCarried/UI/RecapPanel.cs`) · also a comment in the code

  Sized properly once Close is placed: see the end of this method. The row's last child is the status label, which takes the room left and right-aligns to the row's edge — left at full width it runs under Close, and every export message loses its tail.

- **`status.AutowrapMode = TextServer.AutowrapMode.WordSmart;`** (`src/WhoCarried/UI/RecapPanel.cs`) · also a comment in the code

  The status fills the room the readouts leave, its words against the row's right edge, and wraps onto a second line when a message is longer than that room. On one line it had to be as wide as its message, so a long one (a failed copy's) widened the row past its edge and ran under Close. Wrapped, it needs no width of its own, and nothing to its left moves.

- **`float rowRoom = 0;`** (`src/WhoCarried/UI/RecapPanel.cs`) · also a comment in the code

  Close is placed by hand rather than by the row, so it has to centre itself on the row's band the way Kit.Center does for everything in it — otherwise the key line and Close sit at different heights. It's placed again whenever its size changes: a substitute font (Chinese) can widen the word after this first measure, and a right edge fixed from the old width pushed Close off the screen. The room the row was given: Godot grows a row to its content, so its Size can't say it overflowed.

- **`void FitKeys()`** (`src/WhoCarried/UI/RecapPanel.cs`) · also a comment in the code

  The hotkey line gives way when the row can't hold it (an older run's dated title, in Chinese): otherwise it runs on under Close.

- **`var followers = new List<Button> { save };`** (`src/WhoCarried/UI/RecapPanel.cs`) · also a comment in the code

  Export as image follows Copy, and each stone after it follows the one before. They all move along if a word comes out wider once it's drawn: a substitute font (Chinese) can widen a word after the first measure, as it did Close's. An older run's recap adds "Back to latest run" (bronze); the recap adds "Run history" (plain).

- **`private static void Clear()`** (`src/WhoCarried/UI/RecapUi.cs`) · also a comment in the code

  Frees the recap and the history page. Cards go back to the game's pool first, before their slots are freed. Each root is hidden as it's freed: hidden, it lets go of key focus, and its key reader can't take focus back from what opens next in the same frame.

- **`private static void OnScreenResized()`** (`src/WhoCarried/UI/RecapUi.cs`) · also a comment in the code

  The game rescales its canvas whenever the window changes (resizing, fullscreen, and with the Auto aspect ratio on its own as screens load), and the recap is laid out for one size. Rebuild the open recap once it settles.

- **`private static void BuildPage(HistoryActions actions)`** (`src/WhoCarried/UI/RecapUi.cs`)

  Builds the page, then closes what was open and puts the page on the recap's layer, so the "More" menu's shade (on the page's root) covers it and goes with it. The page is built first: its key reader remembers what has focus when it's made, and a page that fails to build leaves the recap as it was.

- **`HBoxContainer? coin = null;`** (`src/WhoCarried/UI/ScoreboardTab.cs`) · also a comment in the code

  Built only when gold is on: a never-parented row and label would leak two nodes per player otherwise.

- **`Label name = who.GetChildren().OfType<Label>().Last();`** (`src/WhoCarried/UI/ScoreboardTab.cs`) · also a comment in the code

  The name gives way to the gold: it trims with "…" before the two can touch. It's found as Who's label, not by its place in the row, so something added to Who can't break every copy.

- **`HBoxContainer? awardLine = null;`** (`src/WhoCarried/UI/SupportTab.cs`) · also a comment in the code

  Whoever gave the most won this kind's award, if they gave enough for it. Built only when it's shown: a never-parented row and its two labels would leak three nodes per card otherwise.

