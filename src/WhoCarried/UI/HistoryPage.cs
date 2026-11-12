using System.Globalization;
using Godot;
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

internal sealed record HistoryHandle(Control Root, Action Refresh, Action<PadCommand> Command);

/// <summary>
/// The run history page, in the recap's window: the stone bar with the title and the way back, the filter row, the
/// list of kept runs (grouped by date when sorted by start) and the side panel for the chosen run, with an arrow on its
/// edge pointing at that run's row. It only draws and reports clicks: RecapUi owns <see cref="HistoryView"/>, reads the
/// runs and opens them.
/// </summary>
internal static class HistoryPage
{
    public static HistoryHandle Create(HistoryView view, Func<string?, Texture2D?> icons, HistoryActions actions, DateTime today)
    {
        var page = new Page(view, icons, actions, today);
        return new HistoryHandle(page.Root, page.Refresh, _ => { });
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

        /// <summary>Registers a hover tooltip on a control. Task 9 supplies the page's tooltip; until then, none.</summary>
        private readonly Action<Control, string, string?> _tip = (_, _, _) => { };

        /// <summary>
        /// The left of the filter row, for the filters (Task 9). It runs from the row's left edge to the key hints.
        /// </summary>
        internal readonly Control Filters;

        /// <summary>The column headings, in column order (HistoryRows.Started … Top), for sorting to turn into buttons.</summary>
        internal readonly Label[] HeadingCells = new Label[7];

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
            _stage = new Control
            {
                Position = new Vector2((screen.X - RecapPanel.DesignW * scale) / 2, (screen.Y - RecapPanel.DesignH * scale) / 2),
                Size = k.V(RecapPanel.DesignW, RecapPanel.DesignH), MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            Root.AddChild(_stage);
            var hints = new PadHints();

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
            k.At(_heading, D(36), D(118), D(HistoryRows.ListWidth), D(30));
            string[] columns =
            {
                "WHO_CARRIED.history.col.started", "WHO_CARRIED.history.col.who", "WHO_CARRIED.history.col.result",
                "WHO_CARRIED.history.col.floor", "WHO_CARRIED.history.col.asc", "WHO_CARRIED.history.col.team", "WHO_CARRIED.history.col.top",
            };
            for (int i = 0; i < columns.Length; i++)
            {
                bool sorts = i is HistoryRows.Started or HistoryRows.Floor or HistoryRows.Asc;
                Label cell = k.Caps(Loc.Text(columns[i]), D(12), sorts ? RecapTheme.Muted : RecapTheme.Faint, D(1.6f), bold: true);
                cell.VerticalAlignment = VerticalAlignment.Center;
                cell.HorizontalAlignment = i is HistoryRows.Floor or HistoryRows.Asc or HistoryRows.Team ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                cell.ClipText = true;
                k.At(cell, D(HistoryRows.ColumnX(i)), 0, D(HistoryRows.ColumnWidth(i)), D(30));
                _heading.AddChild(cell);
                HeadingCells[i] = cell;
            }
            _stage.AddChild(_heading);
            // A little wider than the rows, so its bar sits in the gap before the side panel instead of over the rows.
            _scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            k.At(_scroll, D(36), D(148), D(HistoryRows.ListWidth + 14), RecapPanel.DesignH - D(148));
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

            Build();
            hints.Attach(Root);
        }

        public void Refresh() => Safe("refreshing run history", Build);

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
            _arrow.GetParent()?.RemoveChild(_arrow);
            _arrow.Visible = false;

            IReadOnlyList<RunEntry> all = _view.Runs;
            _mates = HistoryList.Mates(all);
            IReadOnlyList<RunEntry> filtered = HistoryList.Sort(HistoryList.Filter(all, _view.Filter), _view.Sort, _view.Descending);
            bool grouped = _view.Sort == HistorySort.Started;
            bool Collapsed(RunEntry run) => grouped && _view.Collapsed.Contains(HistoryList.GroupOf(run.Started, _today));
            List<RunEntry> shown = filtered.Where(r => !Collapsed(r)).ToList();
            // Only a filter moves the selection: a run hidden in a collapsed group stays chosen.
            if (_view.Selected == null || filtered.All(r => r.Name != _view.Selected))
                _view.Selected = HistoryList.Select(shown, null) ?? HistoryList.Select(filtered, null);

            _subtitle.Text = all.Count == 0 ? ""
                : _view.Filter.Any
                    ? Loc.Text("WHO_CARRIED.history.showing", filtered.Count.ToString(CultureInfo.InvariantCulture), HistoryText.Runs(all.Count))
                    : Loc.Text("WHO_CARRIED.history.kept", HistoryText.Runs(all.Count));
            _keys.Visible = all.Count > 0;
            _heading.Visible = all.Count > 0;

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
                Control row = HistoryRows.Row(k, run, _mates, selected, run.Name == _view.Latest, stripe++ % 2 == 1, _today, _tip);
                RunEntry clicked = run;
                row.GuiInput += input => Safe("choosing a run", () => Click(input, clicked));
                row.Resized += () => Safe("history arrow", PlaceArrow);
                _rows[run.Name] = row;
                _content.AddChild(row);
            }
            if (filtered.Count == 0)
            {
                // Task 9 adds the Clear filters button under this line.
                _content.AddChild(k.Gap(0, D(70)));
                _content.AddChild(Centered(k.Text(Loc.Text("WHO_CARRIED.history.no_match"), D(18), RecapTheme.Muted)));
            }
            if (all.Count == 1)
            {
                Label first = k.Text(Loc.Text("WHO_CARRIED.history.first"), D(16), RecapTheme.Muted);
                first.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                first.CustomMinimumSize = new Vector2(k.U(D(HistoryRows.ListWidth - 32)), 0);
                first.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                HBoxContainer inset = k.Row(0);
                inset.AddChild(k.Gap(D(16), 0));
                inset.AddChild(first);
                _content.AddChild(k.Gap(0, D(14)));
                _content.AddChild(inset);
            }
            _content.AddChild(k.Gap(0, D(44)));

            ShowPane(filtered);
            AfterLayout(keep);
        }

        /// <summary>A date group's heading: − or + (collapsed), the group, and how many runs it holds.</summary>
        private Control GroupHeading(DateGroup group, int count)
        {
            Kit k = _k;
            bool shut = _view.Collapsed.Contains(group);
            var heading = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
            Vector2 size = k.V(D(HistoryRows.ListWidth), D(shut ? 43 : 38));
            heading.CustomMinimumSize = size;
            heading.Size = size;
            heading.AddThemeStyleboxOverride("panel", RecapTheme.Box(new Color(1, 1, 1, shut ? 0.022f : 0), k.U(D(7))));
            HBoxContainer line = k.Row(D(10));
            Label sign = k.Text(shut ? "+" : "−", D(16), RecapTheme.Gold, bold: true);
            sign.CustomMinimumSize = new Vector2(k.U(D(11)), 0);
            sign.HorizontalAlignment = HorizontalAlignment.Center;
            line.AddChild(Kit.Center(sign));
            line.AddChild(Kit.Center(k.Text(HistoryText.Group(group, _today), D(14), RecapTheme.Gold, true, Ink.None, D(0.56f))));
            line.AddChild(Kit.Center(k.Text(HistoryText.Runs(count), D(13), RecapTheme.Faint)));
            line.Position = k.V(D(16), D(13));
            line.Size = k.V(D(HistoryRows.ListWidth - 32), D(21));
            heading.AddChild(line);
            if (!shut) return heading;
            // A shut group sits a little apart from the one above it.
            VBoxContainer spaced = k.Column(0);
            spaced.AddChild(k.Gap(0, D(4)));
            spaced.AddChild(heading);
            return spaced;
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
            _arrow.GetParent()?.RemoveChild(_arrow);
            _arrow.Visible = false;
            if (filtered.FirstOrDefault(r => r.Name == _view.Selected) is not RunEntry run) return;
            _pane = _k.At(HistoryRows.Pane(_k, run, _mates, run.Name == _view.Latest, () => Open(run), _tip), D(962), D(HistoryRows.PaneTop));
            _stage.AddChild(_pane);
            _stage.AddChild(_arrow);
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
