using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

internal sealed record HotkeyLine(Button Cap, Label Text, Label Hint, Action<HewnStone.CapLook> Look);

internal sealed record RecapChrome(Action? OnHistory = null, Action? OnLatest = null, string? Title = null, string? Note = null);

internal sealed record PanelHandle(Control Root, TabContainer Tabs, Label Status, HotkeyLine Hotkey, Live Live, IReadOnlyList<PadTab> Pads,
                                   Action Close, Action Save, Action Copy, Action<bool> ShowCopied);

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
        root.AddChild(Table.Backdrop(k, liveScene: true));

        var stage = new Control
        {
            Position = new Vector2((screen.X - DesignW * scale) / 2, (screen.Y - DesignH * scale) / 2),
            Size = k.V(DesignW, DesignH), MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        root.AddChild(stage);

        Label status = k.Text("", 15, RecapTheme.Faint);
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

        var navigation = new TimelineTab.Navigation(tabs);
        tabs.AddChild(Safe(k, 0, pads[0], () => ScoreboardTab.Create(k, view, live, deal: true, pads[0], chrome?.Note, navigation.Open)));
        tabs.AddChild(Safe(k, 1, pads[1], () => AwardsTab.Create(k, view, live)));
        tabs.AddChild(Safe(k, 2, pads[2], () => SourcesTab.Create(k, view, live, pads[2])));
        tabs.AddChild(Safe(k, 3, pads[3], () => DebuffsTab.Create(k, view, live, pads[3])));
        tabs.AddChild(Safe(k, 4, pads[4], () => SupportTab.Create(k, view, live, pads[4])));
        tabs.AddChild(Safe(k, 5, pads[5], () => TimelineTab.Create(k, view, live, navigation, hints, pads[5])));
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

    private static Control Safe(Kit k, int index, PadTab pad, Func<Control> build)
    {
        try
        {
            return Named(build(), index);
        }
        catch (Exception e)
        {
            Tracker.LogError($"recap view {Views[index]}", e);
            pad.Rows.Clear();
            pad.Scroll = null;
            Control failed = k.Box(DesignW, DesignH);
            failed.AddChild(k.At(k.Text(Loc.Text("WHO_CARRIED.error.view"), 18, RecapTheme.Muted), 40, 160));
            return Named(failed, index);
        }
    }

    public static Vector2 ScreenSize()
    {
        try { return ((SceneTree)Engine.GetMainLoop()).Root.GetVisibleRect().Size; }
        catch (Exception) { return new Vector2(1920, 1080); }
    }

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

        HBoxContainer keys = k.Row(10);
        Button cap = HewnStone.Cap(k, HotkeyBinding.Name ?? "—");
        Label keyText = k.Text(HotkeyBinding.Name == null ? Loc.Text("WHO_CARRIED.hotkey.unbound") : Loc.Text("WHO_CARRIED.hotkey.toggle"), 17, RecapTheme.Faint);
        Label keyHint = k.Caps("", 13, RecapTheme.Faint, 2);
        cap.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        cap.TooltipText = keyText.Text;
        keyText.Visible = HotkeyBinding.Name == null;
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

    public static Control Coin(Kit k, string? iconKey, Color ring, float size)
    {
        var coin = new Panel { CustomMinimumSize = k.V(size, size), Size = k.V(size, size), MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat box = RecapTheme.Box(RecapTheme.Ink, k.U(size / 2), ring, k.U(2));
        coin.AddThemeStyleboxOverride("panel", box);
        if (k.Icon(iconKey) is Texture2D icon) coin.AddChild(k.At(k.Pic(icon, size * 0.84f, size * 0.84f), size * 0.08f, size * 0.08f));
        return coin;
    }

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

    internal static void Paint(Control stroke, TextureRect brush, Vector2 size, bool animate, ref Tween? painting)
    {
        brush.Position = Vector2.Zero;
        brush.Size = size;
        painting?.Kill();
        if (animate && stroke.IsInsideTree())
        {
            stroke.Size = new Vector2(0, size.Y);
            painting = stroke.CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            painting.TweenProperty(stroke, "size", size, 0.16);
        }
        else
        {
            stroke.Size = size;
        }
    }

    private static Control Nav(Kit k, TabContainer tabs, PadHints hints, Button copy, Button save, RecapChrome? chrome)
    {
        const float top = HandLayout.TabsTop;
        Control nav = k.At(k.Box(1520, 50), 40, top);
        var buttons = new List<Button>();
        var outline = k.Stretch(GameArt.Get(GameArt.TabStroke), 0, 42, new Color("45dce6"));
        outline.MouseFilter = Control.MouseFilterEnum.Ignore;
        nav.AddChild(outline);
        Texture2D? face = GameArt.Get(GameArt.TabFace);
        StyleBox Face(Color tint) => face == null
            ? RecapTheme.Box(new Color("263c46"), k.U(5))
            : new StyleBoxTexture { Texture = face, ModulateColor = tint };
        StyleBox normal = Face(new Color(0.82f, 0.88f, 0.9f));
        StyleBox selected = Face(Colors.White);
        StyleBox hover = Face(new Color(1.18f, 1.18f, 1.18f));
        StyleBox pressed = Face(new Color(0.7f, 0.7f, 0.7f));
        float x = 0;
        for (int i = 0; i < Views.Length; i++)
        {
            int index = i;
            var tab = new Button { Text = Loc.Text(Views[i]), Flat = false, FocusMode = Control.FocusModeEnum.None, MouseFilter = Control.MouseFilterEnum.Stop };
            if (RecapTheme.Bold is Font font) tab.AddThemeFontOverride("font", font);
            tab.AddThemeFontSizeOverride("font_size", k.F(19));
            tab.AddThemeColorOverride("font_outline_color", RecapTheme.Ink);
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
                tab.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            float width = (RecapTheme.Bold?.GetStringSize(tab.Text, HorizontalAlignment.Left, -1, k.F(19)).X ?? tab.Text.Length * k.U(10)) / k.S;
            tab.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            width = Math.Max(106, width + 22);
            tab.Position = k.V(x, -7);
            tab.AddThemeStyleboxOverride("hover", hover);
            tab.AddThemeStyleboxOverride("pressed", pressed);
            tab.AddThemeStyleboxOverride("hover_pressed", pressed);
            tab.AddThemeColorOverride("font_hover_color", RecapTheme.Gold);
            tab.AddThemeColorOverride("font_pressed_color", RecapTheme.Text);
            tab.AddThemeConstantOverride("outline_size", k.F(2));
            tab.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { Pressed: true } wheel) return;
                int step = wheel.ButtonIndex switch
                {
                    MouseButton.WheelUp => -1,
                    MouseButton.WheelDown => 1,
                    _ => 0
                };
                if (step == 0) return;
                tabs.CurrentTab = Math.Clamp(tabs.CurrentTab + step, 0, Views.Length - 1);
                tab.AcceptEvent();
            };
            tab.Size = k.V(width, 42);
            tab.Pressed += () => tabs.CurrentTab = index;
            nav.AddChild(tab);
            buttons.Add(tab);
            x += width + 3;
        }

        float slabY = HandLayout.TabLine - HewnStone.SlabHeight - HewnStone.ShadowDrop - top;
        copy.Position = k.V(x + 36, slabY);
        Panel copyShadow = HewnStone.Shadow(k, copy);
        nav.AddChild(copyShadow);
        nav.AddChild(copy);
        Vector2 copyRest = copy.Position;
        HewnStone.Lift(copy, k, () => copyRest);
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
            float width = copy.Visible ? Math.Max(copy.Size.X, copy.GetCombinedMinimumSize().X) : -k.U(16);
            float total = width + followers.Sum(b => k.U(16) + Math.Max(b.Size.X, b.GetCombinedMinimumSize().X));
            float left = Math.Max(k.U(x + 32), k.U(1520) - total);
            copyRest = new Vector2(left, k.U(slabY));
            copy.Position = copyRest;
            copyShadow.Position = copyRest + k.V(0, HewnStone.ShadowDrop);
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
            followers[i].MinimumSizeChanged += PlaceFollowers;
            followers[i].Resized += PlaceFollowers;
            nav.AddChild(shadows[i]);
            nav.AddChild(followers[i]);
            HewnStone.Lift(followers[i], k, () => rests[index]);
        }

        float glyphY = (HandLayout.TabsBottom - top - 28) / 2;
        TextureRect previous = k.At(k.Pic(null, 28, 28), -34, glyphY);
        TextureRect next = k.At(k.Pic(null, 28, 28), x + 1, glyphY);
        foreach (TextureRect glyph in new[] { previous, next })
        {
            glyph.Visible = false;
            nav.AddChild(glyph);
        }
        hints.Glyph(previous, MegaInput.viewDeckAndTabLeft);
        hints.Glyph(next, MegaInput.viewExhaustPileAndTabRight);

        int marked = -1;
        void Mark(int active)
        {
            if (active < 0 || active >= buttons.Count) return;
            for (int i = 0; i < buttons.Count; i++)
            {
                if (marked >= 0 && i != active && i != marked) continue;
                bool on = i == active;
                buttons[i].AddThemeColorOverride("font_color", on ? RecapTheme.Text : RecapTheme.Muted);
                buttons[i].AddThemeStyleboxOverride("normal", on ? selected : normal);
            }
            marked = active;
            outline.Position = buttons[active].Position;
            outline.Size = buttons[active].Size;
        }
        Mark(0);
        tabs.TabChanged += index => Mark((int)index);
        return nav;
    }
}

internal static class Table
{
    public static Control Backdrop(Kit k, bool liveScene = false)
    {
        var table = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        table.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        if (liveScene)
        {
            var shade = new ColorRect
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Material = new ShaderMaterial { Shader = new Shader { Code = """
                    shader_type canvas_item;
                    uniform sampler2D scene : hint_screen_texture, filter_linear_mipmap;
                    void fragment() {
                        vec3 backdrop = textureLod(scene, SCREEN_UV, 4.0).rgb;
                        COLOR = vec4(backdrop * 0.18 + vec3(0.034, 0.042, 0.052), 1.0);
                    }
                    """ } }
            };
            shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            table.AddChild(shade);
            return table;
        }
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
