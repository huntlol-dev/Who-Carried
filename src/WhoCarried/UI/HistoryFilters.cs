using System.Globalization;
using Godot;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

/// <summary>One filter the controller can step to: the control to mark, what pressing it does, and its focus mark.</summary>
internal sealed record FilterEntry(Control Control, Action Press, Action<bool> Focus)
{
    /// <summary>Which filter it is ("who:All", "result:Victory", "mate:id", "more", "clear"), so a rebuilt row keeps the mark on it.</summary>
    public string Key { get; init; } = "";
}

/// <summary>
/// The left of the history page's filter row: who (All, Co-op, Solo), the result (Victories, Defeats), the three
/// teammates you've played with most and "More …" for everyone else, then "Clear filters" while a filter is on. The
/// entries look like the recap's tabs: a word, then its count in a fixed slot, and the gold brush stroke under the ones
/// that are on. Nothing moves when a count or a choice changes: the top three are fixed, and a teammate picked from the
/// "More" menu is shown on the "More" entry itself.
/// </summary>
internal static class HistoryFilters
{
    private static float D(float mock) => HistoryRows.D(mock);

    private static readonly string[] ButtonStates = { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" };

    /// <summary>The entry just turned on, so the rebuilt row paints its stroke in; the rest show theirs at once.</summary>
    private static string? _justOn;

    /// <summary>The open "More" menu (with the shade that closes it), and its entries for the controller.</summary>
    private static Control? _menu;
    private static IReadOnlyList<FilterEntry> _menuEntries = Array.Empty<FilterEntry>();

    /// <summary>True while the "More" menu is open.</summary>
    public static bool MenuOpen => _menu != null && GodotObject.IsInstanceValid(_menu) && !_menu.IsQueuedForDeletion();

    /// <summary>The open "More" menu's enabled entries, top to bottom; empty when it's shut.</summary>
    public static IReadOnlyList<FilterEntry> MenuEntries => MenuOpen ? _menuEntries : Array.Empty<FilterEntry>();

    /// <summary>Shuts the "More" menu if it's open. Safe to call from the menu's own input.</summary>
    public static void CloseMenu()
    {
        Control? menu = _menu;
        _menu = null;
        _menuEntries = Array.Empty<FilterEntry>();
        if (menu == null || !GodotObject.IsInstanceValid(menu)) return;
        menu.Visible = false;
        menu.QueueFree();
    }

    /// <summary>
    /// The left of the filter row. onChange gets the filter after a click. Returns the row and, for the controller,
    /// its entries left to right with what each one does.
    /// </summary>
    public static (Control Row, IReadOnlyList<FilterEntry> Entries) Create(Kit k, HistoryView view, IReadOnlyList<Mate> mates,
        Action<HistoryFilter> onChange, Action<Control, string, string?> tip)
    {
        CloseMenu();
        string? paint = _justOn;
        _justOn = null;
        HBoxContainer row = k.Row(D(4));
        row.Name = "FilterEntries";
        var entries = new List<FilterEntry>();
        // With one run or none there is nothing to filter.
        if (view.Runs.Count < 2) return (row, entries);

        HistoryFilter filter = view.Filter;
        int Count(HistoryFilter f) => HistoryList.Count(view.Runs, f);

        // Rebuilding the row happens after the click is over, never inside the button's own signal.
        void Choose(HistoryFilter next, string? on)
        {
            if (next == filter) return;
            _justOn = on;
            Callable.From(() => Safe("changing the history filter", () => onChange(next))).CallDeferred();
        }

        void Add(Chip chip, string key)
        {
            row.AddChild(Kit.Center(chip.Button));
            if (chip.Entry != null) entries.Add(chip.Entry with { Key = key });
        }

        // Who: one is always on. An entry's count is what clicking it would show; for the one that's on, what shows.
        foreach ((WhoFilter who, string word) in new[]
                 {
                     (WhoFilter.All, Loc.Text("WHO_CARRIED.history.who.all")),
                     (WhoFilter.Coop, Loc.Text("WHO_CARRIED.history.who.coop")),
                     (WhoFilter.Solo, Loc.Text("WHO_CARRIED.history.who.solo")),
                 })
        {
            HistoryFilter next = filter.WithWho(who);
            string key = "who:" + who;
            Add(Entry(k, word, Number(Count(next)), filter.Who == who, filter.Who == who || Count(next) > 0, paint == key, () => Choose(next, key), tip), key);
        }
        row.AddChild(Divider(k));

        // The result: click to turn on, click again to turn off.
        foreach ((RunResult result, string word) in new[]
                 {
                     (RunResult.Victory, Loc.Text("WHO_CARRIED.history.result.victories")),
                     (RunResult.Defeat, Loc.Text("WHO_CARRIED.history.result.defeats")),
                 })
        {
            bool on = filter.Result == result;
            HistoryFilter next = filter.ToggleResult(result);
            int count = Count(on ? filter : next);
            string key = "result:" + result;
            Add(Entry(k, word, Number(count), on, on || count > 0, paint == key, () => Choose(next, on ? null : key), tip), key);
        }

        // Played with: the top three never move; a teammate picked from "More" shows on the "More" entry.
        if (mates.Count > 0)
        {
            row.AddChild(Divider(k));
            Label label = k.Caps(Loc.Text("WHO_CARRIED.history.played_with"), D(12), RecapTheme.Faint, D(1.56f), bold: true);
            row.AddChild(Kit.Center(label));
            row.AddChild(k.Gap(D(2), 0));
            HistoryFilter WithMate(string id) => filter.MateId == id ? filter : filter.ToggleMate(id);
            foreach (Mate mate in mates.Take(HistoryList.TopMates))
            {
                bool on = filter.MateId == mate.Id;
                int count = Count(WithMate(mate.Id));
                string key = "mate:" + mate.Id;
                HistoryFilter next = filter.ToggleMate(mate.Id);
                Add(Entry(k, HistoryText.Name(mate.Name), Number(count), on, on || count > 0, paint == key,
                    () => Choose(next, on ? null : key), tip), key);
            }

            List<Mate> rest = mates.Skip(HistoryList.TopMates).ToList();
            if (rest.Count > 0)
            {
                Mate? picked = filter.MateId == null ? null : rest.FirstOrDefault(m => m.Id == filter.MateId);
                Chip more = null!;
                void Toggle()
                {
                    if (MenuOpen) CloseMenu();
                    else OpenMenu(k, row, more, rest, filter, Count, Choose, tip);
                }
                more = picked != null
                    ? Entry(k, HistoryText.Name(picked.Name), Number(Count(filter)), true, true, paint == "mate:" + picked.Id, Toggle, tip)
                    : Entry(k, Loc.Text("WHO_CARRIED.history.more"), "▼", false, true, false, Toggle, tip, countSlot: false);
                Add(more, "more");
            }
        }

        // Clear filters, only while one is on.
        if (filter.Any)
        {
            row.AddChild(k.Gap(D(10), 0));
            Add(Clear(k, () => Choose(new HistoryFilter(), null)), "clear");
        }

        row.TreeExiting += CloseMenu;
        return (row, entries);
    }

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>A built entry: the button, its word (the "More" entry lights it while the menu is open) and, when it can be pressed, its controller entry.</summary>
    private sealed record Chip(Button Button, Action<bool> Lit, FilterEntry? Entry);

    /// <summary>
    /// A flat button like a recap tab: the word in 18 px, faint when off and white when on, cut at 88 px, then the count
    /// in 14 px in a fixed 25 px slot. A disabled entry is dimmed and takes no mouse. One that's on has the brush stroke.
    /// </summary>
    private static Chip Entry(Kit k, string word, string count, bool on, bool enabled, bool paint, Action press,
                              Action<Control, string, string?> tip, bool countSlot = true)
    {
        var button = new Button
        {
            Flat = true, FocusMode = Control.FocusModeEnum.None, Disabled = !enabled,
            MouseFilter = enabled ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore,
        };
        foreach (string state in ButtonStates) button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        if (!enabled) button.Modulate = new Color(1, 1, 1, 0.4f);

        Color rest = on ? RecapTheme.Text : RecapTheme.Faint;
        Label label = k.Text(word, D(18), rest, bold: true);
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        Label number = k.Text(count, D(14), RecapTheme.Faint);

        float padX = k.U(D(9)), padTop = k.U(D(2)), padBottom = k.U(D(6)), gap = k.U(D(6));
        float wordWidth = Math.Min(Kit.Measure(label) + 1, k.U(D(88)));
        float wordHeight = label.GetMinimumSize().Y;
        float countWidth = countSlot ? k.U(D(25)) : Kit.Measure(number) + 1;
        // The count sits on the word's baseline.
        float drop = Ascent(label) - Ascent(number);
        Vector2 size = new(padX * 2 + wordWidth + gap + countWidth, padTop + wordHeight + padBottom);
        button.CustomMinimumSize = size;
        button.Size = size;

        Panel focus = FocusMark(k, size);
        button.AddChild(focus);
        label.Position = new Vector2(padX, padTop);
        label.CustomMinimumSize = new Vector2(wordWidth, 0);
        label.Size = new Vector2(wordWidth, wordHeight);
        button.AddChild(label);
        number.Position = new Vector2(padX + wordWidth + gap, padTop + drop);
        number.Size = new Vector2(countWidth, number.GetMinimumSize().Y);
        button.AddChild(number);

        if (on)
        {
            // The brush stroke under the entry, its width less 4 px; painted in only on the entry just pressed.
            var stroke = new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
            TextureRect brush = k.Stretch(GameArt.Get(GameArt.Brush), 0, D(13), RecapTheme.Gold);
            stroke.AddChild(brush);
            Vector2 strokeSize = new(Math.Max(0, size.X - k.U(D(4))), k.U(D(13)));
            stroke.Position = new Vector2(k.U(D(2)), size.Y + k.U(D(9)) - strokeSize.Y);
            Tween? painting = null;
            RecapPanel.Paint(stroke, brush, strokeSize, false, ref painting);
            button.AddChild(stroke);
            if (paint)
            {
                bool painted = false;
                stroke.TreeEntered += () => Safe("painting a filter", () =>
                {
                    if (painted) return;
                    painted = true;
                    RecapPanel.Paint(stroke, brush, strokeSize, true, ref painting);
                });
            }
        }

        if (!enabled) return new Chip(button, _ => { }, null);

        bool hovered = false, focused = false, lit = false;
        void Light() => label.AddThemeColorOverride("font_color", hovered || focused || lit ? RecapTheme.Text : rest);
        void Lit(bool on)
        {
            lit = on;
            if (GodotObject.IsInstanceValid(label)) Light();
        }
        button.MouseEntered += () => { hovered = true; Light(); };
        button.MouseExited += () => { hovered = false; Light(); };
        button.Pressed += () => Safe("pressing a filter", press);
        // The word takes the mouse only for its tooltip (shown when it's cut); a click passes on to the button.
        label.MouseFilter = Control.MouseFilterEnum.Pass;
        tip(label, word, null);
        void Focus(bool on)
        {
            focused = on;
            if (GodotObject.IsInstanceValid(focus)) focus.Visible = on;
            if (GodotObject.IsInstanceValid(label)) Light();
        }
        return new Chip(button, Lit, new FilterEntry(button, () => Safe("pressing a filter", press), Focus));
    }

    /// <summary>"Clear filters": gold, underlined, a little apart from the entries.</summary>
    private static Chip Clear(Kit k, Action press)
    {
        var button = new Button { Flat = true, FocusMode = Control.FocusModeEnum.None, MouseFilter = Control.MouseFilterEnum.Stop };
        foreach (string state in ButtonStates) button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        Label label = k.Text(Loc.Text("WHO_CARRIED.history.clear"), D(16), RecapTheme.Gold, bold: true);
        Vector2 text = new(Kit.Measure(label) + 1, label.GetMinimumSize().Y);
        float padX = k.U(D(2)), padY = k.U(D(4));
        Vector2 size = new(text.X + padX * 2, text.Y + padY * 2);
        button.CustomMinimumSize = size;
        button.Size = size;
        Panel focus = FocusMark(k, size);
        button.AddChild(focus);
        label.Position = new Vector2(padX, padY);
        label.Size = text;
        button.AddChild(label);
        // The underline, 3 px under the baseline.
        float baseline = padY + Ascent(label) + k.U(D(3));
        button.AddChild(new ColorRect
        {
            Color = new Color(RecapTheme.Gold, 0.85f), MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new Vector2(padX, baseline), Size = new Vector2(text.X - 1, Math.Max(1, k.U(1))),
        });
        button.MouseEntered += () => label.AddThemeColorOverride("font_color", new Color("ffe08a"));
        button.MouseExited += () => label.AddThemeColorOverride("font_color", RecapTheme.Gold);
        button.Pressed += () => Safe("clearing the history filters", press);
        return new Chip(button, _ => { },
            new FilterEntry(button, () => Safe("clearing the history filters", press), on => focus.Visible = on));
    }

    /// <summary>The controller's focus mark: a 1.5 px gold rounded outline round the entry, hidden until the entry has focus.</summary>
    private static Panel FocusMark(Kit k, Vector2 size)
    {
        var mark = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false, Size = size };
        StyleBoxFlat box = RecapTheme.Box(RecapTheme.Clear, k.U(D(6)), RecapTheme.Gold, Math.Max(1, k.U(D(1.5f))));
        mark.AddThemeStyleboxOverride("panel", box);
        return mark;
    }

    /// <summary>A thin upright line between the groups (1 × 22 px, 14 % white, 8 px each side).</summary>
    private static Control Divider(Kit k)
    {
        Control holder = k.Box(D(17), D(22));
        holder.AddChild(k.At(new ColorRect { Color = new Color(1, 1, 1, 0.14f), MouseFilter = Control.MouseFilterEnum.Ignore }, D(8), 0, D(1), D(22)));
        return Kit.Center(holder);
    }

    private static float Ascent(Label label)
    {
        int size = label.GetThemeFontSize("font_size");
        return label.GetThemeFont("font")?.GetAscent(size) ?? size * 0.93f;
    }

    // ------------------------------------------------------------------ the "More" menu

    /// <summary>
    /// Everyone outside the top three, most played with first: a tip-style panel 320 wide under the "More" entry
    /// (kept inside the page's right edge), a heading, and a list that scrolls past 440 px. The chosen teammate is gold;
    /// one who would show nothing is dimmed. A click outside shuts it; a click on a teammate picks them and shuts it.
    /// </summary>
    private static void OpenMenu(Kit k, Control row, Chip more, IReadOnlyList<Mate> rest, HistoryFilter filter,
        Func<HistoryFilter, int> count, Action<HistoryFilter, string?> choose, Action<Control, string, string?> tip)
    {
        if (!more.Button.IsInsideTree()) return;
        // The menu goes on top of the whole page, so it covers the list and its shade catches clicks anywhere.
        Control host = more.Button;
        while (host.GetParent() is Control parent) host = parent;
        Control stage = host;
        for (Node? n = row.GetParent(); n != null; n = n.GetParent())
            if (n is Control c && c.Name == HistoryPage.StageName)
            {
                stage = c;
                break;
            }

        var shade = new Control { Name = "WhoCarriedFilterMenu", MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        shade.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true } click
                || click.ButtonIndex is not (MouseButton.Left or MouseButton.Right or MouseButton.Middle)) return;
            shade.AcceptEvent();
            Safe("closing the history menu", CloseMenu);
        };

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        StyleBoxFlat box = k.TipBox(0, 0, alpha: 0.98f);
        box.SetCornerRadiusAll((int)Math.Round(k.U(D(11))));
        box.SetBorderWidthAll((int)Math.Max(1, Math.Round(k.U(D(1.5f)))));
        panel.AddThemeStyleboxOverride("panel", box);
        float width = k.U(D(320));
        panel.CustomMinimumSize = new Vector2(width, 0);
        VBoxContainer body = k.Column(0);
        panel.AddChild(body);

        // The heading: "Everyone else".
        MarginContainer head = Margins(k, 16, 12, 16, 8);
        HBoxContainer headLine = k.Row(D(12));
        headLine.AddChild(Kit.Center(k.Caps(Loc.Text("WHO_CARRIED.history.everyone_else"), D(12), RecapTheme.Faint, D(1.56f), bold: true)));
        head.AddChild(headLine);
        body.AddChild(head);
        body.AddChild(new ColorRect { Color = RecapTheme.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore });

        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, MouseFilter = Control.MouseFilterEnum.Pass };
        MarginContainer inset = Margins(k, 6, 6, 6, 6);
        inset.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        VBoxContainer list = k.Column(0);
        inset.AddChild(list);
        scroll.AddChild(inset);
        body.AddChild(scroll);

        var entries = new List<FilterEntry>();
        foreach (Mate mate in rest)
        {
            bool chosen = filter.MateId == mate.Id;
            int runs = count(chosen ? filter : filter.ToggleMate(mate.Id));
            bool enabled = chosen || runs > 0;
            string name = HistoryText.Name(mate.Name);
            HistoryFilter next = filter.ToggleMate(mate.Id);
            string? key = chosen ? null : "mate:" + mate.Id;
            void Pick()
            {
                CloseMenu();
                choose(next, key);
            }

            var item = new PanelContainer { MouseFilter = enabled ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore };
            StyleBoxFlat itemBox = RecapTheme.Box(RecapTheme.Clear, k.U(D(7)));
            itemBox.ContentMarginLeft = itemBox.ContentMarginRight = k.U(D(10));
            itemBox.ContentMarginTop = k.U(D(6));
            itemBox.ContentMarginBottom = k.U(D(7));
            item.AddThemeStyleboxOverride("panel", itemBox);
            if (!enabled) item.Modulate = new Color(1, 1, 1, 0.4f);
            HBoxContainer line = k.Row(D(12));
            Label who = k.Text(name, D(17), chosen ? RecapTheme.Gold : RecapTheme.Text, bold: true);
            who.ClipText = true;
            who.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            who.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            who.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
            Label times = k.Text(HistoryText.Runs(runs), D(14), RecapTheme.Faint);
            times.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
            line.AddChild(who);
            line.AddChild(times);
            item.AddChild(line);
            list.AddChild(item);
            if (!enabled) continue;

            bool hovered = false, focused = false;
            void Light() => itemBox.BgColor = hovered || focused ? new Color(1, 1, 1, 0.07f) : RecapTheme.Clear;
            item.MouseEntered += () => { hovered = true; Light(); };
            item.MouseExited += () => { hovered = false; Light(); };
            item.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                item.AcceptEvent();
                Safe("choosing a teammate", Pick);
            };
            who.MouseFilter = Control.MouseFilterEnum.Pass;
            tip(who, name, null);
            entries.Add(new FilterEntry(item, () => Safe("choosing a teammate", Pick), on =>
            {
                focused = on;
                Light();
                if (on && scroll.IsInsideTree()) scroll.EnsureControlVisible(item);
            }) { Key = "mate:" + mate.Id });
        }

        shade.AddChild(panel);
        host.AddChild(shade);
        // Sized once it's in the tree (the fonts only measure there): the whole list, scrolling past 440 px.
        void Fit()
        {
            if (!GodotObject.IsInstanceValid(panel)) return;
            scroll.CustomMinimumSize = new Vector2(0, Math.Min(inset.GetCombinedMinimumSize().Y, k.U(D(440))));
            panel.Size = panel.GetCombinedMinimumSize();
        }
        Fit();
        inset.MinimumSizeChanged += () => Safe("sizing the history menu", Fit);
        Vector2 size = panel.GetCombinedMinimumSize();
        Rect2 at = more.Button.GetGlobalRect();
        Vector2 origin = host.GlobalPosition;
        Rect2 bounds = new(stage.GlobalPosition - origin, stage.Size);
        float right = bounds.End.X - (stage == host ? 0 : k.U(D(36)));
        float x = Math.Max(bounds.Position.X, Math.Min(at.Position.X - origin.X, right - size.X));
        float top = row.GetParent() is Control filters ? filters.GetGlobalRect().End.Y : at.End.Y;
        panel.Position = new Vector2(x, top - origin.Y + k.U(D(2)));

        _menu = shade;
        _menuEntries = entries;
        // The "More" entry reads white while its menu is open.
        more.Lit(true);
        shade.TreeExiting += () => Safe("closing the history menu", () => more.Lit(false));
    }

    private static MarginContainer Margins(Kit k, float left, float top, float right, float bottom)
    {
        var margins = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margins.AddThemeConstantOverride("margin_left", (int)Math.Round(k.U(D(left))));
        margins.AddThemeConstantOverride("margin_top", (int)Math.Round(k.U(D(top))));
        margins.AddThemeConstantOverride("margin_right", (int)Math.Round(k.U(D(right))));
        margins.AddThemeConstantOverride("margin_bottom", (int)Math.Round(k.U(D(bottom))));
        return margins;
    }

    private static void Safe(string what, Action action)
    {
        try { action(); }
        catch (Exception e) { Tracker.LogError(what, e); }
    }
}
