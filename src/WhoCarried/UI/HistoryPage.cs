using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

/// <summary>What the page shows and remembers. One per game session, kept by RecapUi.</summary>
internal sealed class HistoryView
{
    public IReadOnlyList<RunEntry> Runs = Array.Empty<RunEntry>();
    public HistoryFilter Filter = new();
    public HistorySort Sort = HistorySort.Started;
    public bool Descending = true;
    public HashSet<DateGroup> Collapsed = new();
    public string? Selected;          // a RunEntry.Name
    public string? Latest;            // the most recently played run's Name
    public int Scroll;                // the list's scroll, in the recap's design px
    public bool Reading;              // true until the first read has come back
}

internal sealed record HistoryActions(Action<RunEntry> Open, Action Back, bool BackIsClose);

/// <summary><paramref name="Say"/> shows a message in the header's subtitle for four seconds.</summary>
internal sealed record HistoryHandle(Control Root, Action Refresh, Action<PadCommand> Command, Action<string> Say);

/// <summary>
/// The run history page, in the recap's window: the stone bar with the title and the way back, the filter row, the
/// list of kept runs (grouped by date when sorted by start) and the side panel for the chosen run, with an arrow on its
/// edge pointing at that run's row. It only draws and reports clicks: RecapUi owns <see cref="HistoryView"/>, reads the
/// runs and opens them.
/// </summary>
internal static class HistoryPage
{
    /// <summary>The name of the page's 1600 × 900 stage, which the "More" menu keeps inside.</summary>
    internal const string StageName = "Stage";

    public static HistoryHandle Create(HistoryView view, Func<string?, Texture2D?> icons, HistoryActions actions, DateTime today)
    {
        var page = new Page(view, icons, actions, today);
        // Keys and the controller: the page takes key focus and acts on every press (null when controller support is off).
        page.Input = PadInput.Attach(page.Root, page.Command, page.MouseMode);
        return new HistoryHandle(page.Root, page.Refresh, page.Command, page.Say);
    }

    private sealed class Page
    {
        private static float D(float mock) => HistoryRows.D(mock);

        private readonly Kit _k;
        private readonly HistoryView _view;
        private readonly HistoryActions _actions;
        private readonly DateTime _today;
        private readonly Control _stage;
        private readonly Label _subtitle;
        private readonly Control _keys;
        private readonly Panel _heading;
        private readonly ScrollContainer _scroll;
        private readonly VBoxContainer _content;
        private readonly Panel _arrow;
        private Control? _pane;
        private readonly Dictionary<string, Control> _rows = new();
        private IReadOnlyList<Mate> _mates = Array.Empty<Mate>();
        private string? _lastClick;
        private ulong _lastClickAt;
        private bool _arrived, _restoring;
        private readonly PadHints _hints;

        /// <summary>The page's key and controller reader; null when controller support is off.</summary>
        internal PadInput? Input;

        /// <summary>The filter the controller's focus mark is on (its key and place in the row), or none.</summary>
        private string? _focusKey;
        private int _focusIndex = -1;

        /// <summary>The open "More" menu the controller is stepping through, and the entry marked in it.</summary>
        private IReadOnlyList<FilterEntry>? _menuList;
        private int _menuIndex = -1;

        /// <summary>The filters' row of entries, and the shoulder-button glyphs either side of it.</summary>
        private Control? _entriesRow;

        /// <summary>Whether the page has runs, and where the key hints start: they give way when the filters need the room.</summary>
        private bool _hasRuns;
        private float _keysLeft;
        private readonly Control _shoulders;
        private readonly TextureRect _shoulderNext;

        /// <summary>Registers a hover tooltip on a control: the page's one tip box (see <see cref="Tip"/>).</summary>
        private readonly Action<Control, string, string?> _tip;
        private readonly PanelContainer _tipBox;
        private readonly Label _tipText, _tipSecond;
        private Control? _tipOn;

        /// <summary>
        /// The left of the filter row, holding the filters. It runs from the row's left edge to the key hints.
        /// </summary>
        internal readonly Control Filters;

        /// <summary>The filter row's entries, left to right, for the controller to step through (rebuilt with the row).</summary>
        internal IReadOnlyList<FilterEntry> FilterEntries { get; private set; } = Array.Empty<FilterEntry>();

        /// <summary>The column headings' words, in column order (HistoryRows.Started … Team).</summary>
        internal readonly Label[] HeadingCells = new Label[6];

        /// <summary>The sorting headings: what they sort by, the word and its drawn mark.</summary>
        private readonly List<(HistorySort Sort, Label Word, SortMarkView Mark)> _sorters = new();

        public Control Root { get; }

        public Page(HistoryView view, Func<string?, Texture2D?> icons, HistoryActions actions, DateTime today)
        {
            _view = view;
            _actions = actions;
            _today = today;
            Vector2 screen = RecapPanel.ScreenSize();
            float scale = Math.Min(screen.X / RecapPanel.DesignW, screen.Y / RecapPanel.DesignH);
            _k = new Kit(scale, icons);
            Kit k = _k;

            Root = new Control { Name = "WhoCarriedHistory", MouseFilter = Control.MouseFilterEnum.Stop };
            Root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            Root.AddChild(Table.Backdrop(k));
            _tip = Tip;
            _stage = new Control
            {
                Name = HistoryPage.StageName,
                Position = new Vector2((screen.X - RecapPanel.DesignW * scale) / 2, (screen.Y - RecapPanel.DesignH * scale) / 2),
                Size = k.V(RecapPanel.DesignW, RecapPanel.DesignH), MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            Root.AddChild(_stage);
            _hints = new PadHints();
            PadHints hints = _hints;

            // The header: the recap's stone bar, "Who Carried? · Run history", the count, and the way back at the right.
            Control bar = RecapPanel.BarBackground(k, screen.X);
            HBoxContainer title = k.Row(D(14));
            title.Position = new Vector2(_stage.Position.X + k.U(D(28)), 0);
            title.Size = new Vector2(k.U(D(1100)), k.U(68));
            HBoxContainer words = k.Row(0);
            words.AddChild(Kit.Center(k.Strong(RecapTexts.ModName + " · ", D(28))));
            words.AddChild(Kit.Center(k.Strong(Loc.Text("WHO_CARRIED.history.open"), D(28), RecapTheme.Gold)));
            title.AddChild(Kit.Center(words));
            _subtitle = k.Text("", D(17), RecapTheme.Muted);
            title.AddChild(Kit.Center(_subtitle));
            bar.AddChild(title);
            HBoxContainer closing = RecapPanel.Closing(k, hints, Loc.Text("WHO_CARRIED.history.back_word"), Back);
            float stageLeft = _stage.Position.X;
            void PlaceClosing()
            {
                Vector2 size = closing.GetCombinedMinimumSize();
                closing.Position = new Vector2(stageLeft + k.U(1566) - size.X, (k.U(68) - size.Y) / 2);
            }
            PlaceClosing();
            closing.MinimumSizeChanged += PlaceClosing;
            closing.Resized += PlaceClosing;
            bar.AddChild(closing);
            Root.AddChild(bar);

            // The filter row: the filters at the left (Task 9), the key hints and the way back at the right.
            Control filterRow = k.At(k.Box(D(1368), D(40)), D(36), D(70));
            _stage.AddChild(filterRow);
            _stage.AddChild(k.At(new ColorRect { Color = RecapTheme.Line, MouseFilter = Control.MouseFilterEnum.Ignore }, D(36), D(110), D(1368), 1));
            Filters = new Control { Name = "Filters", MouseFilter = Control.MouseFilterEnum.Ignore };
            filterRow.AddChild(Filters);
            // The shoulder buttons either side of the filters, in controller mode only (as the recap's tabs have them).
            _shoulders = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            float glyphY = (D(40 - 6) - 28) / 2;
            TextureRect previousGlyph = k.At(k.Pic(null, 28, 28), -34, glyphY);
            _shoulderNext = k.At(k.Pic(null, 28, 28), 0, glyphY);
            foreach (TextureRect glyph in new[] { previousGlyph, _shoulderNext })
            {
                glyph.Visible = false;
                _shoulders.AddChild(glyph);
            }
            hints.Glyph(previousGlyph, MegaInput.viewDeckAndTabLeft);
            hints.Glyph(_shoulderNext, MegaInput.viewExhaustPileAndTabRight);
            filterRow.AddChild(_shoulders);
            Filters.Resized += () => Safe("history shoulder hints", PlaceShoulders);
            // The key hints: PadHints hides them in controller mode, and the page hides their holder when there are no runs.
            HBoxContainer keys = k.Row(D(5));
            var hintKeys = new (string Key, string? Word)[] { ("↑", null), ("↓", "WHO_CARRIED.history.hint.choose"), ("Enter", "WHO_CARRIED.history.hint.open") };
            foreach ((string key, string? word) in hintKeys)
            {
                Button cap = HewnStone.Cap(k, key);
                cap.MouseFilter = Control.MouseFilterEnum.Ignore;
                keys.AddChild(Kit.Center(cap));
                if (word != null)
                {
                    keys.AddChild(Kit.Center(k.Text(Loc.Text(word), D(14), RecapTheme.Muted)));
                    keys.AddChild(k.Gap(D(8), 0));
                }
            }
            hints.MouseOnly(keys);
            _keys = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            _keys.AddChild(keys);
            filterRow.AddChild(_keys);
            Button back = HewnStone.Slab(k, Loc.Text(actions.BackIsClose ? "WHO_CARRIED.action.close" : "WHO_CARRIED.history.back"),
                HewnStone.SlabHeight, HewnStoneArt.Palette.Plain);
            back.Pressed += Back;
            Panel backShadow = HewnStone.Shadow(k, back);
            Vector2 backRest = Vector2.Zero;
            void PlaceRow()
            {
                float width = Math.Max(back.Size.X, back.GetCombinedMinimumSize().X);
                float y = (filterRow.Size.Y - k.U(HewnStone.SlabHeight + HewnStone.ShadowDrop)) / 2;
                backRest = new Vector2(filterRow.Size.X - width, y);
                back.Position = backRest;
                backShadow.Position = backRest + k.V(0, HewnStone.ShadowDrop);
                Vector2 keySize = keys.GetCombinedMinimumSize();
                keys.Size = keySize;
                _keys.Size = keySize;
                _keys.Position = new Vector2(backRest.X - k.U(D(12)) - keySize.X, (filterRow.Size.Y - keySize.Y) / 2);
                _keysLeft = _keys.Position.X;
                float right = _keys.Visible && keys.Visible ? _keys.Position.X : backRest.X;
                Filters.Position = Vector2.Zero;
                Filters.Size = new Vector2(Math.Max(0, right - k.U(D(12))), filterRow.Size.Y);
            }
            PlaceRow();
            back.MinimumSizeChanged += PlaceRow;
            back.Resized += PlaceRow;
            keys.MinimumSizeChanged += PlaceRow;
            keys.VisibilityChanged += PlaceRow;
            _keys.VisibilityChanged += PlaceRow;
            filterRow.AddChild(backShadow);
            filterRow.AddChild(back);
            HewnStone.Lift(back, k, () => backRest);

            // The list: a heading row that stays put, and the rows scrolling under it.
            _heading = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
            _heading.AddThemeStyleboxOverride("panel", RecapTheme.Box(new Color("172131"), k.U(D(6))));
            k.At(_heading, D(36), D(118), D(HistoryRows.ListWidth), D(HistoryRows.HeadingHeight));
            string[] columns =
            {
                "WHO_CARRIED.history.col.started", "WHO_CARRIED.history.col.who", "WHO_CARRIED.history.col.result",
                "WHO_CARRIED.history.col.floor", "WHO_CARRIED.history.col.asc", "WHO_CARRIED.history.col.team",
            };
            for (int i = 0; i < columns.Length; i++)
            {
                HistorySort? sort = i switch
                {
                    HistoryRows.Started => HistorySort.Started,
                    HistoryRows.Floor => HistorySort.Floor,
                    HistoryRows.Asc => HistorySort.Ascension,
                    HistoryRows.Team => HistorySort.TeamDamage,
                    _ => null,
                };
                bool right = i is HistoryRows.Floor or HistoryRows.Asc or HistoryRows.Team;
                Label cell = k.Caps(Loc.Text(columns[i]), D(12), sort != null ? RecapTheme.Muted : RecapTheme.Faint, D(1.6f), bold: true);
                cell.VerticalAlignment = VerticalAlignment.Center;
                cell.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                cell.ClipText = true;
                HeadingCells[i] = cell;
                if (sort is not HistorySort by)
                {
                    k.At(cell, D(HistoryRows.ColumnX(i)), 0, D(HistoryRows.ColumnWidth(i)), D(HistoryRows.HeadingHeight));
                    _heading.AddChild(cell);
                    continue;
                }
                _heading.AddChild(SortHeading(cell, by, right, i));
            }
            _stage.AddChild(_heading);
            // A little wider than the rows, so its bar sits in the gap before the side panel instead of over the rows.
            _scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            k.At(_scroll, D(36), D(150), D(HistoryRows.ListWidth + 14), RecapPanel.DesignH - D(150));
            _content = k.Column(D(2));
            _scroll.AddChild(_content);
            _stage.AddChild(_scroll);
            _scroll.GetVScrollBar().ValueChanged += value => Safe("history scroll", () =>
            {
                if (!_restoring) _view.Scroll = (int)Math.Round(value / k.S);
                PlaceArrow();
            });
            _scroll.Resized += () => Safe("history scroll", PlaceArrow);

            // The arrow on the side panel's edge, pointing at the chosen row.
            _arrow = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false, Size = k.V(D(14), D(14)) };
            StyleBoxFlat arrowBox = RecapTheme.Box(new Color("0e131c"), 0);
            arrowBox.BorderColor = new Color(RecapTheme.Gold, 0.6f);
            arrowBox.BorderWidthLeft = arrowBox.BorderWidthBottom = 1;
            _arrow.AddThemeStyleboxOverride("panel", arrowBox);
            _arrow.PivotOffset = _arrow.Size / 2;
            _arrow.RotationDegrees = 45;
            // It stays on the stage for the page's life (so it's freed with it) and is moved above each new panel.
            _stage.AddChild(_arrow);

            // The page's one tooltip: the recap's tip box, the text in 15.5 px with an optional second line under it.
            _tipBox = k.Tip(D(12), D(6));
            _tipBox.Visible = false;
            _tipBox.ZIndex = 10;
            VBoxContainer tipLines = k.Column(0);
            _tipText = k.Text("", D(15.5f), RecapTheme.Text, bold: true);
            _tipSecond = k.Text("", D(13.5f), RecapTheme.Muted);
            tipLines.AddChild(_tipText);
            tipLines.AddChild(_tipSecond);
            _tipBox.AddChild(tipLines);

            Build();
            hints.Attach(Root);
            Root.AddChild(_tipBox);
        }

        public void Refresh() => Safe("refreshing run history", Build);

        /// <summary>The header's count line, and a message shown in its place for a while (<see cref="Say"/>).</summary>
        private string _count = "";
        private string? _said;
        private int _sayVersion;

        /// <summary>A message in the header's subtitle for four seconds, then the count again (unless a newer message came).</summary>
        public void Say(string text) => Safe("history message", () =>
        {
            int version = ++_sayVersion;
            _said = text;
            _subtitle.Text = text;
            Later.Run(4.0, () =>
            {
                if (version != _sayVersion || !GodotObject.IsInstanceValid(_subtitle)) return;
                _said = null;
                _subtitle.Text = _count;
            });
        });

        private void Back() => Safe("leaving run history", _actions.Back);

        private void Open(RunEntry run)
        {
            if (run.Result == RunResult.Unreadable) return;
            Safe("opening a run from history", () => _actions.Open(run));
        }

        /// <summary>Rebuilds the rows and the side panel from the view, keeping the scroll where it was.</summary>
        private void Build()
        {
            Kit k = _k;
            int keep = _view.Scroll;
            _restoring = true;
            HideTip(null);
            foreach (Node child in _content.GetChildren())
            {
                _content.RemoveChild(child);
                child.QueueFree();
            }
            _rows.Clear();
            if (_pane != null && GodotObject.IsInstanceValid(_pane))
            {
                _pane.GetParent()?.RemoveChild(_pane);
                _pane.QueueFree();
            }
            _pane = null;
            _arrow.Visible = false;

            IReadOnlyList<RunEntry> all = _view.Runs;
            _mates = HistoryList.Mates(all);
            (IReadOnlyList<RunEntry> filtered, IReadOnlyList<RunEntry> shown) = Rows();
            bool grouped = _view.Sort == HistorySort.Started;
            // Only a filter moves the selection: a run hidden in a collapsed group stays chosen.
            if (_view.Selected == null || filtered.All(r => r.Name != _view.Selected))
                _view.Selected = HistoryList.Select(shown, null) ?? HistoryList.Select(filtered, null);

            _count = all.Count == 0 ? ""
                : _view.Filter.Any
                    ? Loc.Text("WHO_CARRIED.history.showing", filtered.Count.ToString(CultureInfo.InvariantCulture), HistoryText.Runs(all.Count))
                    : Loc.Text("WHO_CARRIED.history.kept", HistoryText.Runs(all.Count));
            _subtitle.Text = _said ?? _count;
            _hasRuns = all.Count > 0;
            _keys.Visible = _hasRuns;
            _heading.Visible = all.Count > 0;
            BuildFilters();
            MarkSort();

            if (all.Count == 0)
            {
                if (_view.Reading)
                {
                    // Said only if the read takes long enough to notice.
                    Label reading = Centered(k.Text(Loc.Text("WHO_CARRIED.history.reading"), D(17), RecapTheme.Muted));
                    reading.Visible = false;
                    _content.AddChild(k.Gap(0, D(150)));
                    _content.AddChild(reading);
                    Later.Run(0.15, () =>
                    {
                        if (GodotObject.IsInstanceValid(reading)) reading.Visible = true;
                    });
                }
                else
                {
                    _content.AddChild(k.Gap(0, D(150)));
                    _content.AddChild(Centered(k.Text(Loc.Text("WHO_CARRIED.history.empty.title"), D(26), RecapTheme.Text, bold: true)));
                    _content.AddChild(k.Gap(0, D(6)));
                    _content.AddChild(Centered(k.Text(Loc.Text("WHO_CARRIED.history.empty.text"), D(17), RecapTheme.Muted)));
                }
                AfterLayout(keep);
                return;
            }

            DateGroup? group = null;
            int stripe = 0;
            foreach (RunEntry run in filtered)
            {
                if (grouped)
                {
                    DateGroup g = HistoryList.GroupOf(run.Started, _today);
                    if (group != g)
                    {
                        group = g;
                        _content.AddChild(GroupHeading(g, filtered.Count(r => HistoryList.GroupOf(r.Started, _today) == g)));
                    }
                    if (_view.Collapsed.Contains(g)) continue;
                }
                bool selected = run.Name == _view.Selected;
                Control row = HistoryRows.Row(k, run, _mates, selected, stripe++ % 2 == 1, _today, _tip);
                RunEntry clicked = run;
                row.GuiInput += input => Safe("choosing a run", () => Click(input, clicked));
                row.Resized += () => Safe("history arrow", PlaceArrow);
                _rows[run.Name] = row;
                _content.AddChild(row);
            }
            if (filtered.Count == 0)
            {
                // A fallback: the dimmed filters keep an empty result out of reach.
                _content.AddChild(k.Gap(0, D(70)));
                _content.AddChild(Centered(k.Text(Loc.Text("WHO_CARRIED.history.no_match"), D(18), RecapTheme.Muted)));
                _content.AddChild(k.Gap(0, D(14)));
                Button clear = HewnStone.Slab(k, Loc.Text("WHO_CARRIED.history.clear"), HewnStone.SlabHeight, HewnStoneArt.Palette.Plain);
                clear.Pressed += () => AfterClick("clearing the history filters", () => SetFilter(new HistoryFilter()));
                CenterContainer middle = new() { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(k.U(D(HistoryRows.ListWidth)), 0) };
                middle.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                middle.AddChild(clear);
                _content.AddChild(middle);
            }
            if (all.Count == 1)
            {
                Label first = k.Text(Loc.Text("WHO_CARRIED.history.first"), D(16), RecapTheme.Muted);
                first.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                first.CustomMinimumSize = new Vector2(k.U(D(HistoryRows.ListWidth - HistoryRows.PadLeft - HistoryRows.PadRight)), 0);
                first.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                HBoxContainer inset = k.Row(0);
                inset.AddChild(k.Gap(D(HistoryRows.PadLeft), 0));
                inset.AddChild(first);
                _content.AddChild(k.Gap(0, D(14)));
                _content.AddChild(inset);
            }
            _content.AddChild(k.Gap(0, D(44)));

            ShowPane(filtered);
            AfterLayout(keep);
        }

        /// <summary>
        /// A date group's heading: a chevron (down when open, right when collapsed), the group, how many runs it holds
        /// and a hairline.
        /// </summary>
        private Control GroupHeading(DateGroup group, int count)
        {
            Kit k = _k;
            bool shut = _view.Collapsed.Contains(group);
            // Pass, not Stop, so the mouse wheel still reaches the list.
            var heading = new Panel { MouseFilter = Control.MouseFilterEnum.Pass, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
            // The same height open or shut, so collapsing a group never moves what's above it.
            Vector2 size = k.V(D(HistoryRows.ListWidth), D(40));
            heading.CustomMinimumSize = size;
            heading.Size = size;
            StyleBoxFlat look = RecapTheme.Box(new Color(1, 1, 1, shut ? 0.022f : 0), k.U(D(7)));
            heading.AddThemeStyleboxOverride("panel", look);
            heading.MouseEntered += () => look.BgColor = new Color(1, 1, 1, 0.04f);
            heading.MouseExited += () => look.BgColor = new Color(1, 1, 1, shut ? 0.022f : 0);
            // A click collapses or opens the group; the selection stays as it is.
            heading.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                heading.AcceptEvent();
                AfterClick("collapsing a history group", () =>
                {
                    if (!_view.Collapsed.Remove(group)) _view.Collapsed.Add(group);
                    Build();
                });
            };
            HBoxContainer line = k.Row(D(8));
            line.AddChild(Kit.Center(HistoryMarks.Chevron(k, !shut, RecapTheme.Gold)));
            line.AddChild(Kit.Center(k.Text(HistoryText.Group(group, _today), D(14), RecapTheme.Gold, true, Ink.None, D(0.56f))));
            line.AddChild(Kit.Center(k.Text(HistoryText.Runs(count), D(13), RecapTheme.Faint)));
            line.AddChild(k.Gap(0, 0));
            line.AddChild(new ColorRect
            {
                Color = RecapTheme.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            });
            line.Position = k.V(D(HistoryRows.PadLeft), D(14));
            line.Size = k.V(D(HistoryRows.ListWidth - HistoryRows.PadLeft - HistoryRows.PadRight), D(21));
            heading.AddChild(line);
            return heading;
        }

        // ------------------------------------------------------------------ filters and sorting

        /// <summary>
        /// The runs the view's filter lets through, in the list's order, and of those the rows that show (a collapsed
        /// group's runs left out, when sorted by Started). Build and a filter change both use this, so they agree.
        /// </summary>
        private (IReadOnlyList<RunEntry> Filtered, IReadOnlyList<RunEntry> Shown) Rows()
        {
            IReadOnlyList<RunEntry> filtered = HistoryList.Sort(HistoryList.Filter(_view.Runs, _view.Filter), _view.Sort, _view.Descending);
            bool grouped = _view.Sort == HistorySort.Started;
            List<RunEntry> shown = filtered
                .Where(r => !grouped || !_view.Collapsed.Contains(HistoryList.GroupOf(r.Started, _today)))
                .ToList();
            return (filtered, shown);
        }

        /// <summary>Rebuilds the filters at the left of the filter row: their counts and strokes follow the view.</summary>
        private void BuildFilters()
        {
            foreach (Node child in Filters.GetChildren())
            {
                Filters.RemoveChild(child);
                child.QueueFree();
            }
            (Control row, IReadOnlyList<FilterEntry> entries) = HistoryFilters.Create(_k, _view, _mates, SetFilter, _tip);
            // The entries sit in the row above its bottom padding, so their strokes rest on the line under it.
            row.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            row.OffsetBottom = -_k.U(D(6));
            Filters.AddChild(row);
            FilterEntries = entries;
            _entriesRow = row;
            row.MinimumSizeChanged += () => Safe("history shoulder hints", () =>
            {
                FitKeys();
                PlaceShoulders();
            });
            _shoulders.Visible = entries.Count > 0;
            FitKeys();
            PlaceShoulders();
            // The menu was shut by the rebuild; the focus mark stays on the same filter, or the one now in its place.
            _menuList = null;
            _menuIndex = -1;
            if (_focusKey == null) return;
            int at = -1;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Key == _focusKey) at = i;
            if (at < 0) at = Math.Min(_focusIndex, entries.Count - 1);
            if (at < 0)
            {
                _focusKey = null;
                _focusIndex = -1;
                return;
            }
            _focusIndex = at;
            _focusKey = entries[at].Key;
            entries[at].Focus(true);
        }

        /// <summary>
        /// Hides the ↑ ↓ / Enter hints when the filters would run under them (many teammates, a long name, Chinese):
        /// the filters matter more, and "Open this run's recap" already shows Enter.
        /// </summary>
        private void FitKeys()
        {
            if (!GodotObject.IsInstanceValid(_keys)) return;
            float width = _entriesRow != null && GodotObject.IsInstanceValid(_entriesRow) ? _entriesRow.GetCombinedMinimumSize().X : 0;
            bool fits = width <= _keysLeft - _k.U(D(12));
            bool show = _hasRuns && fits;
            if (_keys.Visible != show) _keys.Visible = show;
        }

        /// <summary>The right shoulder glyph follows the last filter entry, 6 px after it.</summary>
        private void PlaceShoulders()
        {
            if (!GodotObject.IsInstanceValid(_shoulderNext)) return;
            float width = _entriesRow != null && GodotObject.IsInstanceValid(_entriesRow) ? _entriesRow.GetCombinedMinimumSize().X : 0;
            _shoulderNext.Position = new Vector2(Math.Min(width, Filters.Size.X) + _k.U(6), _shoulderNext.Position.Y);
        }

        // ------------------------------------------------------------------ keys and controller

        /// <summary>
        /// One press. With no filter marked: up and down choose a row, Confirm opens it, cancel goes back and the
        /// shoulder buttons put the mark on the filter row. With one marked: the shoulder buttons step along the row,
        /// Confirm presses it, cancel puts the mark away, and up or down put it away and choose a row. While the "More"
        /// menu is open the shoulder buttons and up and down step through it, Confirm picks and cancel shuts it.
        /// </summary>
        public void Command(PadCommand command) => Safe("history controller", () =>
        {
            if (!GodotObject.IsInstanceValid(Root) || !Root.IsInsideTree()) return;
            if (HistoryFilters.MenuOpen && MenuCommand(command)) return;
            switch (command)
            {
                case PadCommand.Up:
                case PadCommand.Down:
                    Unfocus();
                    StepRow(command == PadCommand.Down ? 1 : -1);
                    break;
                case PadCommand.ScrollUp:
                case PadCommand.ScrollDown:
                    PadTab.Scrolls(_scroll, _k.U(PadTab.ScrollStep))(command == PadCommand.ScrollDown ? 1 : -1);
                    break;
                case PadCommand.Save:
                    if (Focused() is FilterEntry entry) Press(entry);
                    else OpenSelected();
                    break;
                case PadCommand.Close:
                    if (Focused() != null)
                    {
                        Unfocus();
                    }
                    else
                    {
                        Input?.ReleaseHeld();
                        Back();
                    }
                    break;
                case PadCommand.TabPrevious:
                case PadCommand.TabNext:
                    StepFilter(command == PadCommand.TabNext ? 1 : -1);
                    break;
            }
        });

        /// <summary>The game went back to the mouse: the focus marks go away.</summary>
        public void MouseMode() => Safe("history controller", () =>
        {
            Unfocus();
            if (MenuFocused() is FilterEntry item) item.Focus(false);
            _menuIndex = -1;
        });

        private FilterEntry? Focused() =>
            _focusKey != null && _focusIndex >= 0 && _focusIndex < FilterEntries.Count ? FilterEntries[_focusIndex] : null;

        private void FocusFilter(int index)
        {
            Focused()?.Focus(false);
            _focusIndex = index;
            _focusKey = FilterEntries[index].Key;
            FilterEntries[index].Focus(true);
        }

        private void Unfocus()
        {
            Focused()?.Focus(false);
            _focusKey = null;
            _focusIndex = -1;
        }

        /// <summary>The shoulder buttons: onto the row at its first or last entry, then along it, wrapping round.</summary>
        private void StepFilter(int step)
        {
            int count = FilterEntries.Count;
            if (count == 0) return;
            FocusFilter(Focused() == null ? (step > 0 ? 0 : count - 1) : PadCursor.NextTab(_focusIndex, step, count));
        }

        /// <summary>
        /// Presses the marked filter as a click would. A filter change rebuilds the row (deferred), and the rebuild puts
        /// the mark back on the same filter; "More" opens its menu, marked on the chosen teammate or the first.
        /// </summary>
        private void Press(FilterEntry entry)
        {
            entry.Press();
            if (entry.Key != "more" || !HistoryFilters.MenuOpen) return;
            IReadOnlyList<FilterEntry> items = HistoryFilters.MenuEntries;
            _menuList = items;
            _menuIndex = -1;
            if (items.Count == 0) return;
            string? chosen = _view.Filter.MateId == null ? null : "mate:" + _view.Filter.MateId;
            int at = 0;
            for (int i = 0; i < items.Count; i++)
                if (items[i].Key == chosen) at = i;
            FocusMenu(at);
        }

        /// <summary>A press while the "More" menu is open. False when the menu has no use for it (scrolling the list).</summary>
        private bool MenuCommand(PadCommand command)
        {
            IReadOnlyList<FilterEntry> items = HistoryFilters.MenuEntries;
            if (!ReferenceEquals(items, _menuList))
            {
                // Opened with the mouse: nothing in it is marked yet.
                _menuList = items;
                _menuIndex = -1;
            }
            switch (command)
            {
                case PadCommand.Close:
                    HistoryFilters.CloseMenu();
                    _menuList = null;
                    _menuIndex = -1;
                    return true;
                case PadCommand.Save:
                    if (MenuFocused() is FilterEntry item)
                    {
                        _menuList = null;
                        _menuIndex = -1;
                        item.Press();
                    }
                    return true;
                case PadCommand.TabPrevious:
                case PadCommand.TabNext:
                    if (items.Count > 0)
                    {
                        int step = command == PadCommand.TabNext ? 1 : -1;
                        FocusMenu(_menuIndex < 0 ? (step > 0 ? 0 : items.Count - 1) : PadCursor.NextTab(_menuIndex, step, items.Count));
                    }
                    return true;
                case PadCommand.Up:
                case PadCommand.Down:
                    if (items.Count > 0)
                    {
                        int step = command == PadCommand.Down ? 1 : -1;
                        FocusMenu(_menuIndex < 0 ? (step > 0 ? 0 : items.Count - 1) : Math.Clamp(_menuIndex + step, 0, items.Count - 1));
                    }
                    return true;
                default:
                    return false;
            }
        }

        private FilterEntry? MenuFocused() =>
            HistoryFilters.MenuOpen && _menuList != null && ReferenceEquals(_menuList, HistoryFilters.MenuEntries)
                && _menuIndex >= 0 && _menuIndex < _menuList.Count ? _menuList[_menuIndex] : null;

        private void FocusMenu(int index)
        {
            MenuFocused()?.Focus(false);
            _menuIndex = index;
            _menuList![index].Focus(true);
        }

        /// <summary>
        /// Up and down: the row before or after the chosen one among the rows that show (a run chosen in a collapsed group
        /// moves to the nearest row that shows that way), brought into view. Stops at either end.
        /// </summary>
        private void StepRow(int step)
        {
            (IReadOnlyList<RunEntry> filtered, IReadOnlyList<RunEntry> shown) = Rows();
            if (shown.Count == 0) return;
            var showing = new HashSet<string>(shown.Select(r => r.Name));
            int from = -1;
            for (int i = 0; i < filtered.Count; i++)
                if (filtered[i].Name == _view.Selected) from = i;
            string? target = null;
            if (from < 0)
            {
                target = (step > 0 ? shown[0] : shown[^1]).Name;
            }
            else
            {
                for (int i = from + step; i >= 0 && i < filtered.Count; i += step)
                    if (showing.Contains(filtered[i].Name))
                    {
                        target = filtered[i].Name;
                        break;
                    }
            }
            if (target != null) Choose(target);
            if (_view.Selected != null && _rows.TryGetValue(_view.Selected, out Control? row) && GodotObject.IsInstanceValid(row))
                _scroll.EnsureControlVisible(row);
        }

        /// <summary>Confirm with no filter marked: opens the chosen run, as its gold button does.</summary>
        private void OpenSelected()
        {
            if (_view.Selected == null) return;
            (IReadOnlyList<RunEntry> filtered, _) = Rows();
            if (filtered.FirstOrDefault(r => r.Name == _view.Selected) is not RunEntry run || run.Result == RunResult.Unreadable) return;
            Input?.ReleaseHeld();
            Open(run);
        }

        /// <summary>
        /// A new filter: the selection stays if its row still shows (not collapsed away), otherwise it moves to the first
        /// row that shows; then the page is rebuilt.
        /// </summary>
        private void SetFilter(HistoryFilter filter)
        {
            if (!GodotObject.IsInstanceValid(Root)) return;
            Safe("changing the history filter", () =>
            {
                _view.Filter = filter;
                (_, IReadOnlyList<RunEntry> shown) = Rows();
                _view.Selected = HistoryList.Select(shown, _view.Selected);
                Build();
            });
        }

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
            // The tracking leaves a little room after the last letter; the line runs that far past the column so the
            // letter itself ends on the numbers' edge (half the tracking, measured on a screenshot).
            if (right) line.OffsetRight = k.U(D(0.8f));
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

        /// <summary>Runs a change after the click that asked for it is over, so no control is freed inside its own signal.</summary>
        private void AfterClick(string what, Action action) => Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(Root)) Safe(what, action);
        }).CallDeferred();

        // ------------------------------------------------------------------ the tooltip

        /// <summary>
        /// Gives a control the page's tooltip. It shows under the control on hover, only when there is something to add:
        /// a label's text that was cut, a second line, or any control that isn't a label (a portrait, the "+N" circle).
        /// </summary>
        private void Tip(Control control, string text, string? second)
        {
            control.MouseEntered += () => Safe("history tooltip", () => ShowTip(control, text, second));
            control.MouseExited += () => Safe("history tooltip", () => HideTip(control));
            control.TreeExiting += () => Safe("history tooltip", () => HideTip(control));
        }

        private void ShowTip(Control control, string text, string? second)
        {
            if (!GodotObject.IsInstanceValid(_tipBox) || !control.IsInsideTree() || !Root.IsInsideTree()) return;
            if (control is Label label && second == null && Kit.Measure(label) <= label.Size.X + 1)
            {
                HideTip(null);
                return;
            }
            Kit k = _k;
            _tipText.Text = text;
            _tipSecond.Text = second ?? "";
            _tipSecond.Visible = second != null;
            // At most 380 px wide; a longer text (the "+N" list of names) wraps.
            float widest = k.U(D(380 - 24));
            foreach (Label line in new[] { _tipText, _tipSecond })
            {
                bool wraps = Kit.Measure(line) > widest;
                line.AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
                line.CustomMinimumSize = new Vector2(wraps ? widest : 0, 0);
                if (wraps) line.Size = new Vector2(widest, line.Size.Y);
            }
            _tipBox.Size = Vector2.Zero;
            Vector2 size = _tipBox.GetCombinedMinimumSize();
            _tipBox.Size = size;

            // Centred under the control, kept on the stage, and above the control when it would run off the bottom.
            Vector2 origin = Root.GlobalPosition;
            Rect2 at = control.GetGlobalRect();
            Rect2 stage = new(_stage.GlobalPosition - origin, _stage.Size);
            float x = at.Position.X - origin.X + at.Size.X / 2 - size.X / 2;
            x = Math.Max(stage.Position.X + k.U(D(8)), Math.Min(stage.End.X - k.U(D(8)) - size.X, x));
            float y = at.End.Y - origin.Y + k.U(D(7));
            if (y + size.Y > stage.End.Y - k.U(D(10))) y = at.Position.Y - origin.Y - size.Y - k.U(D(7));
            _tipBox.Position = new Vector2(x, y);
            _tipBox.Visible = true;
            _tipOn = control;
        }

        /// <summary>Hides the tooltip if it belongs to <paramref name="from"/> (or always, with null).</summary>
        private void HideTip(Control? from)
        {
            if (from != null && from != _tipOn) return;
            _tipOn = null;
            if (GodotObject.IsInstanceValid(_tipBox)) _tipBox.Visible = false;
        }

        private Label Centered(Label label)
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(_k.U(D(HistoryRows.ListWidth)), 0);
            label.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            return label;
        }

        private void ShowPane(IReadOnlyList<RunEntry> filtered)
        {
            if (_pane != null && GodotObject.IsInstanceValid(_pane))
            {
                _pane.GetParent()?.RemoveChild(_pane);
                _pane.QueueFree();
            }
            _pane = null;
            _arrow.Visible = false;
            if (filtered.FirstOrDefault(r => r.Name == _view.Selected) is not RunEntry run) return;
            _pane = _k.At(HistoryRows.Pane(_k, run, _mates, run.Name == _view.Latest, () => Open(run), _tip, _hints), D(962), D(HistoryRows.PaneTop));
            _stage.AddChild(_pane);
            _hints.Refresh();
            _stage.MoveChild(_arrow, -1);
            PlaceArrow();
        }

        /// <summary>A click chooses the row; a second click on it within 400 ms opens it.</summary>
        private void Click(InputEvent input, RunEntry run)
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            ulong now = Time.GetTicksMsec();
            bool again = _lastClick == run.Name && now - _lastClickAt <= 400;
            _lastClick = again ? null : run.Name;
            _lastClickAt = now;
            Choose(run.Name);
            if (again) Open(run);
        }

        /// <summary>Moves the selection without rebuilding the list: the two rows change their look and the panel follows.</summary>
        private void Choose(string name)
        {
            if (name == _view.Selected) return;
            if (_view.Selected != null && _rows.TryGetValue(_view.Selected, out Control? old)) HistoryRows.Mark(_k, old, false);
            _view.Selected = name;
            if (_rows.TryGetValue(name, out Control? row)) HistoryRows.Mark(_k, row, true);
            ShowPane(HistoryList.Filter(_view.Runs, _view.Filter));
        }

        /// <summary>
        /// Once the list has been laid out: the scroll goes back where it was, and the first time rows are shown the
        /// chosen one is brought into view by the nearest edge.
        /// </summary>
        private void AfterLayout(int keep)
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            void Once()
            {
                tree.ProcessFrame -= Once;
                if (!GodotObject.IsInstanceValid(_scroll)) return;
                Safe("history layout", () =>
                {
                    _restoring = false;
                    _scroll.ScrollVertical = (int)Math.Round(keep * _k.S);
                    if (!_arrived && _view.Selected != null && _rows.TryGetValue(_view.Selected, out Control? row))
                    {
                        _arrived = true;
                        _scroll.EnsureControlVisible(row);
                    }
                    _view.Scroll = (int)Math.Round(_scroll.ScrollVertical / _k.S);
                    PlaceArrow();
                });
            }
            tree.ProcessFrame += Once;
        }

        /// <summary>
        /// Puts the arrow level with the middle of the chosen row; hides it when that row is collapsed away or outside the
        /// part of the list that shows.
        /// </summary>
        private void PlaceArrow()
        {
            if (_pane == null || !GodotObject.IsInstanceValid(_pane) || !GodotObject.IsInstanceValid(_arrow)) return;
            if (_view.Selected == null || !_rows.TryGetValue(_view.Selected, out Control? row) || !GodotObject.IsInstanceValid(row)
                || !row.IsInsideTree() || !_stage.IsInsideTree())
            {
                _arrow.Visible = false;
                return;
            }
            float middle = row.GlobalPosition.Y - _stage.GlobalPosition.Y + row.Size.Y / 2;
            float margin = _k.U(D(12));
            bool inList = middle >= _scroll.Position.Y + margin && middle <= _scroll.Position.Y + _scroll.Size.Y - margin;
            bool onPane = middle >= _pane.Position.Y + _k.U(D(20)) && middle <= _pane.Position.Y + _pane.Size.Y - _k.U(D(20));
            _arrow.Position = new Vector2(_pane.Position.X - _k.U(D(8)), middle - _arrow.Size.Y / 2);
            _arrow.Visible = inList && onPane;
        }

        private static void Safe(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Tracker.LogError(what, e); }
        }
    }
}
