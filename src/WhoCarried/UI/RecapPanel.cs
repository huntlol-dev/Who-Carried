using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

/// <summary>The bar's hotkey readout: the cap with the key on it, the words beside it, and the faint prompt hint.</summary>
internal sealed record HotkeyLine(Button Cap, Label Text, Label Hint, Action<HewnStone.CapLook> Look);

/// <summary>What the recap's chrome shows beyond the view. All null for a recap opened the old way.</summary>
/// <param name="OnHistory">"Run history", after Export as image.</param>
/// <param name="OnLatest">"Back to latest run", between Export as image and "Run history" (an older run's recap).</param>
/// <param name="Title">Shown after "Who Carried? ·" in place of the result word (an older run's result and start).</param>
/// <param name="Note">A muted line under the tabs (an older run whose details weren't saved).</param>
internal sealed record RecapChrome(Action? OnHistory = null, Action? OnLatest = null, string? Title = null, string? Note = null);

/// <summary>
/// What the caller needs to drive an open recap: switch views, show a status message, push live updates, and what the
/// controller and mouse can do (each view's rows, close, save, copy), and the Copied look on the copy button.
/// </summary>
internal sealed record PanelHandle(Control Root, TabContainer Tabs, Label Status, HotkeyLine Hotkey, Live Live, IReadOnlyList<PadTab> Pads,
                                   Action Close, Action Save, Action Copy, Action<bool> ShowCopied);

/// <summary>
/// The full-screen recap in the "Dealt" style: the card table, the game's top bar with the result and the run's
/// numbers, brush-underlined tabs, and eight views that update in place while it's open. Laid out at 1600×900 design
/// pixels and scaled to the screen. The dev preview captures the views by index, in this order.
/// </summary>
internal static class RecapPanel
{
    public const float DesignW = 1600, DesignH = 900;
    private static readonly string[] Views = { "WHO_CARRIED.tab.scoreboard", "WHO_CARRIED.tab.awards", "WHO_CARRIED.tab.sources", "WHO_CARRIED.tab.debuffs", "WHO_CARRIED.tab.support", "WHO_CARRIED.tab.timeline", "WHO_CARRIED.tab.defense", "WHO_CARRIED.tab.decks" };

    public static PanelHandle Create(RecapView view, Func<string?, Texture2D?> icons, CardVisuals? cards,
                                     Action onClose, Action<PanelHandle> onSave, Action<PanelHandle> onCopy, RecapChrome? chrome = null)
    {
        Vector2 screen = ScreenSize();
        float scale = Math.Min(screen.X / DesignW, screen.Y / DesignH);
        var k = new Kit(scale, icons);
        var live = new Live();

        var root = new Control { Name = "WhoCarried", MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(Table.Backdrop(k));

        var stage = new Control
        {
            Position = new Vector2((screen.X - DesignW * scale) / 2, (screen.Y - DesignH * scale) / 2),
            Size = k.V(DesignW, DesignH), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        root.AddChild(stage);

        Label status = k.Text("", 15, RecapTheme.Faint);
        // Copy to clipboard is the main action, on the bronze stone; Export as image sits beside it on the plain one.
        Button copy = HewnStone.Slab(k, Loc.Text("WHO_CARRIED.action.copy_image"), HewnStone.SlabHeight);
        HoldWidth(copy, Loc.Text("WHO_CARRIED.action.copied"));
        Color copyIdle = copy.GetThemeColor("font_color"), copyHover = copy.GetThemeColor("font_hover_color");
        Button save = HewnStone.Slab(k, Loc.Text("WHO_CARRIED.action.save_image"), HewnStone.SlabHeight, HewnStoneArt.Palette.Plain);
        var tabs = new TabContainer { TabsVisible = false, Size = stage.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        tabs.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        stage.AddChild(tabs);
        PadTab[] pads = Views.Select(_ => new PadTab()).ToArray();
        PanelHandle? handle = null;
        void Save() => onSave(handle!);
        void Copy() => onCopy(handle!);
        // "Copied", in green, while the status line says how to paste; then the label again.
        void ShowCopied(bool copied)
        {
            // Hold the width the slab has now before its word changes: a substitute font (Chinese) can widen the label
            // after HoldWidth's first measure, and the shorter "Copied" would drop the slab back to that narrower hold,
            // moving Export as image left while it shows.
            copy.CustomMinimumSize = new Vector2(Math.Max(copy.CustomMinimumSize.X, copy.Size.X), copy.CustomMinimumSize.Y);
            copy.Text = Loc.Text(copied ? "WHO_CARRIED.action.copied" : "WHO_CARRIED.action.copy_image");
            copy.AddThemeColorOverride("font_color", copied ? RecapTheme.Green : copyIdle);
            copy.AddThemeColorOverride("font_hover_color", copied ? RecapTheme.Green : copyHover);
        }
        var hints = new PadHints();
        Control bar = TopBar(k, view, status, onClose, live, screen.X, stage.Position.X, hints, chrome?.Title, out HotkeyLine hotkeyLine);
        handle = new PanelHandle(root, tabs, status, hotkeyLine, live, pads, onClose, Save, Copy, ShowCopied);

        tabs.AddChild(Safe(k, 0, pads[0], () => ScoreboardTab.Create(k, view, live, deal: true, pads[0], chrome?.Note)));
        tabs.AddChild(Safe(k, 1, pads[1], () => AwardsTab.Create(k, view, live)));
        tabs.AddChild(Safe(k, 2, pads[2], () => SourcesTab.Create(k, view, live, pads[2])));
        tabs.AddChild(Safe(k, 3, pads[3], () => DebuffsTab.Create(k, view, live, pads[3])));
        tabs.AddChild(Safe(k, 4, pads[4], () => SupportTab.Create(k, view, live, pads[4])));
        tabs.AddChild(Safe(k, 5, pads[5], () => TimelineTab.Create(k, view, live, pads[5])));
        tabs.AddChild(Safe(k, 6, pads[6], () => DefenseTab.Create(k, view, live)));
        tabs.AddChild(Safe(k, 7, pads[7], () => DecksTab.Create(k, view, cards, live, pads[7])));

        copy.Pressed += Copy;
        save.Pressed += Save;
        if (GameCompat.Confirm is StringName confirm) hints.OnButton(save, confirm);
        root.AddChild(bar);
        stage.AddChild(Nav(k, tabs, hints, copy, save, chrome));
        hints.Attach(root);
        return handle;
    }

    private static Control Named(Control view, int index)
    {
        view.Name = Views[index].Split('.')[^1];
        return view;
    }

    /// <summary>One view; if it fails to build, a note in its place so the rest of the recap still opens.</summary>
    private static Control Safe(Kit k, int index, PadTab pad, Func<Control> build)
    {
        try
        {
            return Named(build(), index);
        }
        catch (Exception e)
        {
            Tracker.LogError($"recap view {Views[index]}", e);
            // Rows the view added before failing could point at half-built controls.
            pad.Rows.Clear();
            pad.Scroll = null;
            Control failed = k.Box(DesignW, DesignH);
            failed.AddChild(k.At(k.Text(Loc.Text("WHO_CARRIED.error.view"), 18, RecapTheme.Muted), 40, 160));
            return Named(failed, index);
        }
    }

    /// <summary>The visible screen in UI units (the game scales its canvas; this is the size our layout sees).</summary>
    public static Vector2 ScreenSize()
    {
        try { return ((SceneTree)Engine.GetMainLoop()).Root.GetVisibleRect().Size; }
        catch (Exception) { return new Vector2(1920, 1080); }
    }

    /// <summary>
    /// The game's top bar across the screen: "Who Carried? · Victory", floor, time, ascension and team damage with the
    /// game's icons, the party, then status. Close stays in the bar while the hotkey and Save image controls sit beside
    /// the tabs, safely below the opening icon. The bar stays at the top of the screen at the game's bar height; on screens taller than 16:9
    /// the views sit centred in the space below it.
    /// </summary>
    private static Control TopBar(Kit k, RecapView view, Label status, Action onClose, Live live, float screenWidth,
                                  float stageLeft, PadHints hints, string? titleText, out HotkeyLine hotkey)
    {
        Control bar = BarBackground(k, screenWidth);

        HBoxContainer row = k.Row(28);
        row.Position = new Vector2(stageLeft + k.U(30), 0);
        row.Size = new Vector2(screenWidth - 2 * (stageLeft + k.U(30)), k.U(68));
        bar.AddChild(row);
        // Sized properly once Close is placed: see the end of this method. The row's last child is the status label,
        // which takes the room left and right-aligns to the row's edge — left at full width it runs under Close, and
        // every export message loses its tail.

        HBoxContainer title = k.Row(0);
        title.AddChild(Kit.Center(k.Strong(RecapTexts.ModName + " · ", 30)));
        Label result = k.Strong("", 30);
        title.AddChild(Kit.Center(result));
        row.AddChild(Kit.Center(title));

        (Control floor, Label floorText) = Stat(k, GameArt.Get(GameArt.Floor));
        (Control time, Label timeText) = Stat(k, GameArt.Get(GameArt.Timer));
        (Control ascension, Label ascensionText) = Stat(k, GameArt.Get(GameArt.Ascension));
        (Control team, Label teamText) = Stat(k, GameArt.Get(GameArt.Swords));
        time.Name = "RecapTimerStat";
        timeText.Name = "RecapTimerText";
        team.Name = "RecapTeamStat";
        foreach (Control stat in new[] { floor, time, ascension, team }) row.AddChild(Kit.Center(stat));
        HBoxContainer party = k.Row(-8);
        row.AddChild(Kit.Center(party));

        // One more of the bar's readouts: it already says floor, time, ascension and damage, so it can say which key
        // opens the thing. The cap is the control — clicking it starts HotkeyRebind listening.
        HBoxContainer keys = k.Row(10);
        Button cap = HewnStone.Cap(k, HotkeyBinding.Name ?? "—");
        Label keyText = k.Text(HotkeyBinding.Name == null ? Loc.Text("WHO_CARRIED.hotkey.unbound") : Loc.Text("WHO_CARRIED.hotkey.toggle"), 17, RecapTheme.Faint);
        Label keyHint = k.Caps("", 13, RecapTheme.Faint, 2);
        keys.AddChild(Kit.Center(cap));
        keys.AddChild(Kit.Center(keyText));
        keys.AddChild(Kit.Center(keyHint));
        row.AddChild(Kit.Center(keys));
        hotkey = new HotkeyLine(cap, keyText, keyHint, look => HewnStone.Dress(cap, k, look));
        if (HotkeyBinding.Name == null) hotkey.Look(HewnStone.CapLook.Unbound);

        // The status fills the room the readouts leave, its words against the row's right edge, and wraps onto a second
        // line when a message is longer than that room. On one line it had to be as wide as its message, so a long one
        // (a failed copy's) widened the row past its edge and ran under Close. Wrapped, it needs no width of its own,
        // and nothing to its left moves.
        status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        status.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(Kit.Center(status));

        // Close is a word, not a stone: it is the one control nobody hunts for, and the key beside it already does the
        // job. The cap and the glyph are the same hint for two devices — PadHints shows exactly one of them. The cap
        // is a button like the hotkey's: clicking it closes too, since that is what it reads as.
        HBoxContainer closing = Closing(k, hints, Loc.Text("WHO_CARRIED.action.close"), onClose);
        // Close is placed by hand rather than by the row, so it has to centre itself on the row's band the way
        // Kit.Center does for everything in it — otherwise the key line and Close sit at different heights.
        // It's placed again whenever its size changes: a substitute font (Chinese) can widen the word after this first
        // measure, and a right edge fixed from the old width pushed Close off the screen.
        // The room the row was given: Godot grows a row to its content, so its Size can't say it overflowed.
        float rowRoom = 0;
        void PlaceClosing()
        {
            Vector2 closingSize = closing.GetCombinedMinimumSize();
            closing.Position = new Vector2(stageLeft + k.U(1566) - closingSize.X, (k.U(68) - closingSize.Y) / 2);
            rowRoom = Math.Max(k.U(200), closing.Position.X - k.U(20) - row.Position.X);
            row.Size = new Vector2(rowRoom, k.U(68));
            FitKeys();
        }
        // The hotkey line gives way when the row can't hold it (an older run's dated title, in Chinese): otherwise it
        // runs on under Close.
        void FitKeys()
        {
            if (!GodotObject.IsInstanceValid(keys)) return;
            float need = row.GetCombinedMinimumSize().X + (keys.Visible ? 0 : keys.GetCombinedMinimumSize().X + k.U(28));
            bool show = need <= rowRoom + 0.5f;
            if (keys.Visible == show) return;
            keys.Visible = show;
            row.Size = new Vector2(rowRoom, k.U(68));
        }
        PlaceClosing();
        closing.MinimumSizeChanged += PlaceClosing;
        closing.Resized += PlaceClosing;
        row.MinimumSizeChanged += FitKeys;
        bar.AddChild(closing);

        string partyShown = "";
        void Apply(RecapView v)
        {
            (string text, Color color) = RecapTexts.Result(v);
            result.Text = titleText ?? text;
            result.AddThemeColorOverride("font_color", color);
            int f = RecapTexts.Floor(v);
            floorText.Text = f.ToString();
            floor.Visible = f > 0;
            string duration = RecapTexts.Duration(v.Facts?.Seconds ?? 0);
            timeText.Text = duration;
            ReserveTimerWidth(k, timeText, duration);
            time.Visible = duration.Length > 0;
            ascensionText.Text = (v.Facts?.Ascension ?? 0).ToString();
            ascension.Visible = (v.Facts?.Ascension ?? 0) > 0;
            teamText.Text = Kit.Num(RecapTexts.TeamDamage(v));
            string signature = string.Join(",", ScoreboardTab.Players(v).Select(p => p.IconKey + p.ColorHex));
            if (signature == partyShown) return;
            partyShown = signature;
            foreach (Node child in party.GetChildren())
            {
                party.RemoveChild(child);
                child.QueueFree();
            }
            foreach (BarRow p in ScoreboardTab.Players(v)) party.AddChild(Kit.Center(Coin(k, p.IconKey, RecapTheme.Accent(p.ColorHex), 38)));
        }
        Apply(view);
        live.On(Apply);
        return bar;
    }

    /// <summary>
    /// The game's top bar art stretched across the screen at the bar's height, or a plain strip when the art can't be
    /// loaded. The recap's bar and the history page's header both stand on it.
    /// </summary>
    public static Control BarBackground(Kit k, float screenWidth)
    {
        var bar = new Control { Size = new Vector2(screenWidth, k.U(74)), MouseFilter = Control.MouseFilterEnum.Ignore };
        TextureRect art = k.Stretch(GameArt.Get(GameArt.TopBar), 0, 0);
        art.Position = Vector2.Zero;
        art.Size = bar.Size;
        if (art.Texture == null)
        {
            var plain = new ColorRect { Color = new Color("1b2635"), Size = art.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
            bar.AddChild(plain);
        }
        bar.AddChild(art);
        return bar;
    }

    /// <summary>
    /// The bar's way out: the controller's cancel glyph, or the keyboard's cancel key on a cap (PadHints shows one of
    /// them), then the word. The cap and the word both call <paramref name="onClose"/>.
    /// </summary>
    public static HBoxContainer Closing(Kit k, PadHints hints, string word, Action onClose)
    {
        HBoxContainer closing = k.Row(9);
        TextureRect closeGlyph = k.Pic(null, 26, 26);
        closeGlyph.Visible = false;
        hints.Glyph(closeGlyph, MegaInput.cancel);
        closing.AddChild(Kit.Center(closeGlyph));
        if (CloseKeyName() is string closeKey)
        {
            Button closeCap = HewnStone.Cap(k, closeKey);
            closeCap.Name = "RecapCloseKey";
            closeCap.Pressed += onClose;
            hints.MouseOnly(closeCap);
            closing.AddChild(Kit.Center(closeCap));
        }
        Button close = HewnStone.Word(k, word);
        close.Pressed += onClose;
        closing.AddChild(Kit.Center(close));
        return closing;
    }

    /// <summary>
    /// The key the game has bound to cancel — the one that already closes the recap through PadInput. Null when the
    /// binding can't be read, in which case Close says nothing about keys, which is how it behaved before.
    /// </summary>
    private static string? CloseKeyName()
    {
        try
        {
            if (NInputManager.Instance is NInputManager manager && GameCompat.Hotkey(manager, MegaInput.cancel) is Key key && key != Key.None)
                return key.ToString();
        }
        catch (Exception e)
        {
            Tracker.LogError("reading the key that closes the recap", e);
        }
        return null;
    }

    /// <summary>Leave room for HH:MM:SS from the first tick; longer runs can grow the slot, but never shrink it.</summary>
    private static void ReserveTimerWidth(Kit k, Label label, string duration)
    {
        if (duration.Length == 0) return;
        string[] parts = duration.Split(':');
        int hourDigits = parts.Length == 3 ? Math.Max(2, parts[0].Length) : 2;
        Font? font = label.GetThemeFont("font");
        int size = label.GetThemeFontSize("font_size");
        float Width(string text) => font?.GetStringSize(text, HorizontalAlignment.Left, -1, size).X
            ?? text.Length * size;
        float widestDigit = 0;
        for (char digit = '0'; digit <= '9'; digit++)
            widestDigit = Math.Max(widestDigit, Width(digit.ToString()));
        float reserved = (hourDigits + 4) * widestDigit + 2 * Width(":")
            + label.GetThemeConstant("outline_size");
        float width = MathF.Ceiling(Math.Max(reserved, Kit.Measure(label)) + k.U(4));
        if (width > label.CustomMinimumSize.X)
            label.CustomMinimumSize = new Vector2(width, label.CustomMinimumSize.Y);
    }

    private static (Control, Label) Stat(Kit k, Texture2D? icon)
    {
        HBoxContainer stat = k.Row(7);
        if (icon != null) stat.AddChild(Kit.Center(k.Pic(icon, 34, 34)));
        Label text = k.Text("", 24, RecapTheme.Text, true, Ink.Soft);
        stat.AddChild(Kit.Center(text));
        return (stat, text);
    }

    /// <summary>A character icon in a dark coin ringed with the player's colour (the party in the top bar).</summary>
    public static Control Coin(Kit k, string? iconKey, Color ring, float size)
    {
        var coin = new Panel { CustomMinimumSize = k.V(size, size), Size = k.V(size, size), MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat box = RecapTheme.Box(RecapTheme.Ink, k.U(size / 2), ring, k.U(2));
        coin.AddThemeStyleboxOverride("panel", box);
        if (k.Icon(iconKey) is Texture2D icon) coin.AddChild(k.At(k.Pic(icon, size * 0.84f, size * 0.84f), size * 0.08f, size * 0.08f));
        return coin;
    }

    /// <summary>Keeps a button wide enough for either of its labels, so switching between them moves nothing beside it.</summary>
    private static void HoldWidth(Button button, string other)
    {
        string shown = button.Text;
        float width = button.GetCombinedMinimumSize().X;
        button.Text = other;
        width = Math.Max(width, button.GetCombinedMinimumSize().X);
        button.Text = shown;
        button.CustomMinimumSize = new Vector2(width, button.CustomMinimumSize.Y);
        button.Size = new Vector2(width, button.Size.Y);
    }

    /// <summary>
    /// A gold brush stroke under a chosen word (the recap's tabs, the history page's filters): the brush fills
    /// <paramref name="size"/>, and its clipping box either shows it whole or grows from nothing, left to right, so it
    /// looks painted on (0.28 s, easing out). Any earlier painting is stopped first.
    /// </summary>
    internal static void Paint(Control stroke, TextureRect brush, Vector2 size, bool animate, ref Tween? painting)
    {
        brush.Position = Vector2.Zero;
        brush.Size = size;
        painting?.Kill();
        if (animate && stroke.IsInsideTree())
        {
            stroke.Size = new Vector2(0, size.Y);
            painting = stroke.CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            painting.TweenProperty(stroke, "size", size, 0.28);
        }
        else
        {
            stroke.Size = size;
        }
    }

    /// <summary>
    /// The tabs: plain words; the chosen one is white with a gold brush stroke under it, painted in left to right
    /// each time a tab is chosen. Stays in sync when the view is switched from code (dev preview).
    /// </summary>
    private static Control Nav(Kit k, TabContainer tabs, PadHints hints, Button copy, Button save, RecapChrome? chrome)
    {
        // Where the tabs sit is shared with the scoreboard, whose cards keep clear of them (HandLayout).
        const float top = HandLayout.TabsTop;
        Control nav = k.At(k.Box(1520, 50), 40, top);
        nav.AddChild(k.At(new ColorRect { Color = RecapTheme.Line, MouseFilter = Control.MouseFilterEnum.Ignore }, 0,
            HandLayout.TabLine - top, 1520, 1));
        // The stroke sits in a clipping box that grows from nothing, so it looks painted on.
        var stroke = new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        TextureRect brush = k.Stretch(GameArt.Get(GameArt.Brush), 0, 16, RecapTheme.Gold);
        stroke.AddChild(brush);
        nav.AddChild(stroke);
        Tween? painting = null;
        var buttons = new List<(Button Button, float X, float Width)>();
        float x = 0;
        for (int i = 0; i < Views.Length; i++)
        {
            int index = i;
            var tab = new Button { Text = Loc.Text(Views[i]), Flat = true, FocusMode = Control.FocusModeEnum.None, MouseFilter = Control.MouseFilterEnum.Stop };
            if (RecapTheme.Bold is Font font) tab.AddThemeFontOverride("font", font);
            tab.AddThemeFontSizeOverride("font_size", k.F(19));
            tab.AddThemeColorOverride("font_outline_color", RecapTheme.Ink);
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
                tab.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            float width = (RecapTheme.Bold?.GetStringSize(tab.Text, HorizontalAlignment.Left, -1, k.F(19)).X ?? tab.Text.Length * k.U(10)) / k.S;
            tab.Position = k.V(x, 0);
            tab.Size = k.V(width, HandLayout.TabsBottom - top);
            tab.Pressed += () => tabs.CurrentTab = index;
            nav.AddChild(tab);
            buttons.Add((tab, x, width));
            x += width + 30;
        }

        // Leave space after the measured, translated tabs (including the controller hint): Copy to clipboard, then
        // Export as image.
        float slabY = HandLayout.TabLine - HewnStone.SlabHeight - HewnStone.ShadowDrop - top;
        copy.Position = k.V(x + 20, slabY);
        Panel copyShadow = HewnStone.Shadow(k, copy);
        nav.AddChild(copyShadow);
        nav.AddChild(copy);
        HewnStone.Lift(copy, k);
        // No pad button presses Copy, so in controller mode it steps aside and the stones after it move up: with
        // their button pictures, an older run's four stones ran past the right edge.
        hints.MouseOnly(copy);
        hints.MouseOnly(copyShadow);
        // Export as image follows Copy, and each stone after it follows the one before. They all move along if a word
        // comes out wider once it's drawn: a substitute font (Chinese) can widen a word after the first measure, as it
        // did Close's. An older run's recap adds "Back to latest run" (bronze); the recap adds "Run history" (plain).
        var followers = new List<Button> { save };
        if (chrome?.OnLatest is Action onLatest)
        {
            Button latest = HewnStone.Slab(k, Loc.Text("WHO_CARRIED.history.latest"), HewnStone.SlabHeight);
            latest.Name = "RecapLatestRun";
            latest.Pressed += onLatest;
            if (GameCompat.ViewMap is StringName viewMap) hints.OnButton(latest, viewMap);
            followers.Add(latest);
        }
        if (chrome?.OnHistory is Action onHistory)
        {
            Button history = HewnStone.Slab(k, Loc.Text("WHO_CARRIED.history.open"), HewnStone.SlabHeight, HewnStoneArt.Palette.Plain);
            history.Name = "RecapRunHistory";
            history.Pressed += onHistory;
            if (GameCompat.TopPanel is StringName topPanel) hints.OnButton(history, topPanel);
            followers.Add(history);
        }
        Panel[] shadows = followers.Select(b => HewnStone.Shadow(k, b)).ToArray();
        var rests = new Vector2[followers.Count];
        void PlaceFollowers()
        {
            // From where each stone rests: a hover lifts it, but only up and down.
            float left = copy.Position.X;
            float width = copy.Visible ? Math.Max(copy.Size.X, copy.GetCombinedMinimumSize().X) : -k.U(16);
            for (int i = 0; i < followers.Count; i++)
            {
                rests[i] = new Vector2(left + width + k.U(16), k.U(slabY));
                followers[i].Position = rests[i];
                shadows[i].Position = rests[i] + k.V(0, HewnStone.ShadowDrop);
                left = rests[i].X;
                width = Math.Max(followers[i].Size.X, followers[i].GetCombinedMinimumSize().X);
            }
        }
        PlaceFollowers();
        copy.MinimumSizeChanged += PlaceFollowers;
        copy.Resized += PlaceFollowers;
        copy.VisibilityChanged += PlaceFollowers;
        for (int i = 0; i < followers.Count; i++)
        {
            int index = i;
            if (i < followers.Count - 1)
            {
                followers[i].MinimumSizeChanged += PlaceFollowers;
                followers[i].Resized += PlaceFollowers;
            }
            nav.AddChild(shadows[i]);
            nav.AddChild(followers[i]);
            HewnStone.Lift(followers[i], k, () => rests[index]);
        }

        // LB and RB either side of the tabs, in controller mode only.
        float glyphY = (HandLayout.TabsBottom - top - 28) / 2;
        TextureRect previous = k.At(k.Pic(null, 28, 28), -34, glyphY);
        TextureRect next = k.At(k.Pic(null, 28, 28), x - 24, glyphY);
        foreach (TextureRect glyph in new[] { previous, next })
        {
            glyph.Visible = false;
            nav.AddChild(glyph);
        }
        hints.Glyph(previous, MegaInput.viewDeckAndTabLeft);
        hints.Glyph(next, MegaInput.viewExhaustPileAndTabRight);

        void Mark(int active, bool animate)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                Button b = buttons[i].Button;
                bool on = i == active;
                b.AddThemeColorOverride("font_color", on ? RecapTheme.Text : RecapTheme.Muted);
                b.AddThemeColorOverride("font_hover_color", RecapTheme.Text);
                b.AddThemeColorOverride("font_pressed_color", RecapTheme.Text);
                b.AddThemeConstantOverride("outline_size", on ? k.F(3) : 0);
            }
            if (active < 0 || active >= buttons.Count) return;
            (_, float bx, float bw) = buttons[active];
            stroke.Position = k.V(bx - 8, 28);
            Paint(stroke, brush, k.V(bw + 16, 16), animate, ref painting);
        }
        Mark(0, animate: false);
        tabs.TabChanged += index => Mark((int)index, animate: true);
        return nav;
    }
}

/// <summary>The card table behind everything: a blue-grey spotlight fading to near black at the edges.</summary>
internal static class Table
{
    public static Control Backdrop(Kit k)
    {
        var table = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        table.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var fill = new ColorRect { Color = RecapTheme.TableDark, MouseFilter = Control.MouseFilterEnum.Ignore };
        fill.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        table.AddChild(fill);
        table.AddChild(Radial(new[] { (0f, RecapTheme.TableLight), (0.55f, RecapTheme.Table), (1f, RecapTheme.TableDark) },
            new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f) + new Vector2(0.62f, 0.62f)));
        table.AddChild(Radial(new[] { (0f, new Color(80 / 255f, 110 / 255f, 150 / 255f, 0.3f)), (1f, new Color(80 / 255f, 110 / 255f, 150 / 255f, 0)) },
            new Vector2(0.36f, 0.5f), new Vector2(0.36f, 0.5f) + new Vector2(0.36f, 0.3f)));
        return table;
    }

    private static TextureRect Radial((float Offset, Color Color)[] stops, Vector2 from, Vector2 to)
    {
        var gradient = new Gradient
        {
            Offsets = stops.Select(s => s.Offset).ToArray(),
            Colors = stops.Select(s => s.Color).ToArray(),
        };
        var rect = new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = gradient, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = from, FillTo = to, Width = 256, Height = 256 },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }
}
