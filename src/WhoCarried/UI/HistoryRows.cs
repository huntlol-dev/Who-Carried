using System.Globalization;
using Godot;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

/// <summary>
/// The run history page's pieces: one row of the list, the side panel for the chosen run, and a player's portrait.
/// Every size here is the mockup's (1440 × 810) and goes through <see cref="D"/> on its way to the kit.
/// </summary>
internal static class HistoryRows
{
    public const float RowHeight = 72;   // mockup px, as every size here
    public const float HeadingHeight = 32;

    /// <summary>Mockup px to the recap's design px (1440 → 1600).</summary>
    public static float D(float mock) => mock * 10f / 9f;

    // The list's columns: Started, Who played, Result, Floor, Asc., Team damage. Text columns on the left, number
    // columns on the right. Who played takes what the others leave of the row: 324, four slots and three gaps.
    public const float ListWidth = 904, PadLeft = 20, PadRight = 20, ColumnGap = 16;
    private static readonly float[] Fixed = { 116, 0, 92, 64, 64, 124 };
    public const int Started = 0, Who = 1, Result = 2, Floor = 3, Asc = 4, Team = 5;

    /// <summary>Who played: every player in an equal slot, the portrait centred in it with the label under it.</summary>
    public const float SlotWidth = 72, SlotGap = 12, Face = 36;

    public static float ColumnWidth(int column) => column == Who
        ? ListWidth - PadLeft - PadRight - Fixed.Sum() - ColumnGap * (Fixed.Length - 1)
        : Fixed[column];

    public static float ColumnX(int column)
    {
        float x = PadLeft;
        for (int i = 0; i < column; i++) x += ColumnWidth(i) + ColumnGap;
        return x;
    }

    /// <summary>The side panel's size: 442 wide, from y 122 to 22 above the bottom of the 810 stage.</summary>
    public const float PaneWidth = 442, PaneTop = 122, PaneBottomGap = 22;
    public static float PaneHeight => 810 - PaneTop - PaneBottomGap;

    private static readonly Color NameGrey = new("cdd4de");
    private static readonly Color BlankRing = new("56637a");
    private static readonly Color UnreadableBar = new("4d596b");
    private static readonly Color GoldHover = new("ffe08a");
    private static readonly Color OnGold = RecapTheme.Plaque;

    public static Color ResultColor(RunResult result) => result switch
    {
        RunResult.Victory => RecapTheme.Gold,
        RunResult.Defeat => RecapTheme.Taken,
        RunResult.Unfinished => RecapTheme.Muted,
        _ => RecapTheme.Faint,
    };

    public static string ResultWord(RunResult result) => result switch
    {
        RunResult.Victory => Loc.Text("WHO_CARRIED.result.victory"),
        RunResult.Defeat => Loc.Text("WHO_CARRIED.result.defeat"),
        RunResult.Unfinished => Loc.Text("WHO_CARRIED.history.unfinished"),
        _ => Loc.Text("WHO_CARRIED.history.unreadable"),
    };

    // ------------------------------------------------------------------ a row

    /// <summary>
    /// One run in the list: a 72 px band with a short bar in the result's colour at its left edge. Hover lights it;
    /// the chosen row is gold-edged (<see cref="Mark"/> changes that without rebuilding the row).
    /// </summary>
    public static Control Row(Kit k, RunEntry run, IReadOnlyList<Mate> mates, bool selected, bool alt, DateTime today,
                              Action<Control, string, string?> tip)
    {
        var row = new Panel
        {
            CustomMinimumSize = k.V(D(ListWidth), D(RowHeight)),
            Size = k.V(D(ListWidth), D(RowHeight)),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            // Pass, not Stop: the wheel has to reach the list's ScrollContainer through the row.
            MouseFilter = Control.MouseFilterEnum.Pass,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        row.SetMeta(SelectedMeta, selected);
        row.SetMeta(AltMeta, alt);
        Dress(k, row, selected, alt, hover: false);
        row.MouseEntered += () => Dress(k, row, IsMarked(row), alt, hover: true);
        row.MouseExited += () => Dress(k, row, IsMarked(row), alt, hover: false);

        bool bad = run.Result == RunResult.Unreadable;
        Color barColor = bad ? UnreadableBar : ResultColor(run.Result);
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
            Clip(unreadable).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            across.AddChild(Kit.Center(unreadable));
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
    }

    private const string SelectedMeta = "who_carried_selected", AltMeta = "who_carried_alt";

    private static bool IsMarked(Control row) => row.HasMeta(SelectedMeta) && row.GetMeta(SelectedMeta).AsBool();

    /// <summary>Marks a row built by <see cref="Row"/> as chosen or not, keeping its hover look.</summary>
    public static void Mark(Kit k, Control row, bool selected)
    {
        if (row is not Panel panel || !GodotObject.IsInstanceValid(panel)) return;
        panel.SetMeta(SelectedMeta, selected);
        bool alt = panel.HasMeta(AltMeta) && panel.GetMeta(AltMeta).AsBool();
        bool hover = panel.IsVisibleInTree() && panel.GetGlobalRect().HasPoint(panel.GetGlobalMousePosition());
        Dress(k, panel, selected, alt, hover);
    }

    private static void Dress(Kit k, Panel row, bool selected, bool alt, bool hover)
    {
        StyleBoxFlat box = selected
            ? RecapTheme.Box(new Color(RecapTheme.Gold, 0.09f), k.U(D(9)), new Color(RecapTheme.Gold, 0.6f), k.U(D(1.5f)))
            : RecapTheme.Box(new Color(1, 1, 1, hover ? 0.06f : alt ? 0.022f : 0), k.U(D(9)));
        row.AddThemeStyleboxOverride("panel", box);
    }

    private static bool Right(int column) => column is Floor or Asc or Team;

    /// <summary>A column's cell: the content centred on the row's height, against the column's left or right edge.</summary>
    private static Control Cell(Kit k, int column, Control content, bool right = false, float shift = 0)
    {
        HBoxContainer cell = k.Row(0);
        cell.Position = k.V(D(ColumnX(column) + shift), 0);
        cell.Size = k.V(D(ColumnWidth(column) - shift), D(RowHeight));
        cell.Alignment = right ? BoxContainer.AlignmentMode.End : BoxContainer.AlignmentMode.Begin;
        if (content is Label label && right) label.HorizontalAlignment = HorizontalAlignment.Right;
        if (content is Label clipped && clipped.ClipText) clipped.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        cell.AddChild(Kit.Center(content));
        return cell;
    }

    private static Control StartedCell(Kit k, RunEntry run, DateTime today, bool bad)
    {
        VBoxContainer when = k.Column(0);
        HBoxContainer day = k.Row(D(6));
        day.AddChild(Kit.Center(T(k, HistoryText.Day(run.Started, today), 17, bad ? RecapTheme.Faint : RecapTheme.Text, bold: !bad)));
        when.AddChild(day);
        when.AddChild(T(k, HistoryText.Time(run.Started), 14, bad ? RecapTheme.Faint : RecapTheme.Muted));
        return when;
    }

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
        Control portrait = Portrait(k, player, run.HasInfo, Face, tip);
        Control face = Crowned(k, portrait, Face, crowned);
        // The crowned portrait says the share too, unless it has a tooltip of its own ("?", the blank circle).
        if (crowned && second != null && portrait.MouseFilter == Control.MouseFilterEnum.Ignore) Tipped(face, tip, label, second);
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
        if (crowned) holder.AddChild(k.At(HistoryMarks.Crown(k), D(size / 2 - HistoryMarks.CrownWidth / 2), D(-5.5f)));
        return holder;
    }

    private static VBoxContainer Slot(Kit k)
    {
        VBoxContainer slot = k.Column(D(2));
        slot.CustomMinimumSize = new Vector2(k.U(D(SlotWidth)), 0);
        return slot;
    }

    private static T Middle<T>(T control) where T : Control
    {
        control.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        return control;
    }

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

    private static string Share(long part, long whole) =>
        (whole > 0 ? Math.Round(100.0 * part / whole) : 0).ToString(CultureInfo.InvariantCulture) + "%";

    // ------------------------------------------------------------------ the portrait

    /// <summary>
    /// A player's character in a coin ringed with their colour. A character whose mod is off is a grey-ringed "?"; a
    /// character that wasn't saved is a blank grey-ringed coin. Each of those two means one thing only.
    /// </summary>
    public static Control Portrait(Kit k, RunPlayer player, bool hasInfo, float size, Action<Control, string, string?> tip)
    {
        string? key = hasInfo ? RecapTexts.PortraitKey(player.CharacterId) : null;
        // The game's own round character icon, as its top bar shows it; the select-screen picture in a coin only for a
        // modded character without one.
        if (hasInfo && k.Icon(RecapTexts.RoundIconKey(player.CharacterId)) is Texture2D round)
        {
            // On a dark disc of the player's colour, ringed in it.
            Color accent = RecapTheme.Accent(player.ColorHex);
            Panel disc = Circle(k, size, accent.Lerp(new Color("0b0f16"), 0.72f), accent);
            float inset = D(size) * 0.1f;
            disc.AddChild(k.At(k.Pic(round, D(size) - inset * 2, D(size) - inset * 2), inset, inset));
            return disc;
        }
        if (key != null && k.Icon(key) != null) return RecapPanel.Coin(k, key, RecapTheme.Accent(player.ColorHex), D(size));
        if (key != null)
        {
            Panel unknown = Circle(k, size, RecapTheme.Inset, RecapTheme.Faint);
            unknown.AddChild(Fill(T(k, "?", size * 0.6f, RecapTheme.Muted, bold: true)));
            return Tipped(unknown, tip, Loc.Text("WHO_CARRIED.history.tip.mod_off"), null);
        }
        Panel blank = Circle(k, size, RecapTheme.Inset, BlankRing);
        return Tipped(blank, tip, Loc.Text("WHO_CARRIED.history.tip.no_character"), null);
    }

    private static Panel Circle(Kit k, float size, Color fill, Color ring)
    {
        var circle = new Panel { CustomMinimumSize = k.V(D(size), D(size)), Size = k.V(D(size), D(size)), MouseFilter = Control.MouseFilterEnum.Ignore };
        circle.AddThemeStyleboxOverride("panel", RecapTheme.Box(fill, k.U(D(size) / 2), ring, k.U(2)));
        return circle;
    }

    // ------------------------------------------------------------------ the side panel

    /// <summary>
    /// The chosen run, in a dark panel beside the list: its date, a line of facts, everyone's damage, any note, the gold
    /// button that opens it and a footer of versions. An unreadable run gets its date, a grey plaque, a note and its
    /// folder, and no button.
    /// </summary>
    public static Control Pane(Kit k, RunEntry run, IReadOnlyList<Mate> mates, bool latest, Action open, Action<Control, string, string?> tip,
        PadHints? hints = null)
    {
        var pane = new PanelContainer
        {
            CustomMinimumSize = k.V(D(PaneWidth), D(PaneHeight)),
            Size = k.V(D(PaneWidth), D(PaneHeight)),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        StyleBoxFlat box = RecapTheme.Box(new Color(11 / 255f, 15 / 255f, 22 / 255f, 0.66f), k.U(D(13)), new Color(1, 1, 1, 0.1f), 1);
        box.ContentMarginTop = k.U(D(18));
        box.ContentMarginLeft = box.ContentMarginRight = k.U(D(22));
        box.ContentMarginBottom = k.U(D(14));
        pane.AddThemeStyleboxOverride("panel", box);
        VBoxContainer body = k.Column(0);
        pane.AddChild(body);
        float inner = PaneWidth - 44 - 2;

        body.AddChild(T(k, HistoryText.LongDate(run.Started), 25, RecapTheme.Text, bold: true));
        body.AddChild(k.Gap(0, D(2)));
        string started = Loc.Text("WHO_CARRIED.history.started", HistoryText.Time(run.Started));
        bool bad = run.Result == RunResult.Unreadable;
        if (!bad)
        {
            started += " · " + (run.Solo
                ? Loc.Text("WHO_CARRIED.summary.solo")
                : Loc.Text("WHO_CARRIED.history.players", run.Players.Count.ToString(CultureInfo.InvariantCulture)));
            if (latest) started += " · " + Loc.Text("WHO_CARRIED.history.latest_run");
        }
        body.AddChild(Wrap(T(k, started, 15.5f, RecapTheme.Muted), k, inner));
        body.AddChild(k.Gap(0, D(12)));
        body.AddChild(Facts(k, run));

        if (bad)
        {
            body.AddChild(k.Gap(0, D(12)));
            body.AddChild(Note(k, null, Loc.Text("WHO_CARRIED.history.note.unreadable"), inner));
            body.AddChild(Grow(k));
            body.AddChild(Footer(k, Loc.Text("WHO_CARRIED.history.folder", run.Name), inner));
            return pane;
        }

        body.AddChild(k.Gap(0, D(13)));
        body.AddChild(new ColorRect { Color = RecapTheme.Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore });
        body.AddChild(k.Gap(0, D(11)));
        body.AddChild(k.Caps(Loc.Text("WHO_CARRIED.history.damage_dealt"), D(12), RecapTheme.Faint, D(1.6f), bold: true));
        VBoxContainer ranks = k.Column(0);
        List<RunPlayer> order = run.Players.OrderByDescending(p => p.Damage).ToList();
        long most = Math.Max(1, order.Count > 0 ? order[0].Damage : 1);
        for (int i = 0; i < order.Count; i++)
        {
            ranks.AddChild(k.Gap(0, D(10)));
            ranks.AddChild(Rank(k, run, order[i], i + 1, most, mates, tip));
        }
        // Past five players (a modded lobby) the list scrolls in the room the panel has left; the button stays put.
        bool scrolls = order.Count > 5;
        if (scrolls)
        {
            var scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            ranks.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            scroll.AddChild(ranks);
            body.AddChild(scroll);
        }
        else
        {
            body.AddChild(ranks);
        }

        foreach (RunPlayer off in run.HasInfo
                     ? run.Players.Where(p => p.CharacterId.Length > 0 && k.Icon(RecapTexts.RoundIconKey(p.CharacterId)) == null
                                 && k.Icon(RecapTexts.PortraitKey(p.CharacterId)) == null)
                         .GroupBy(p => p.CharacterName.Length > 0 ? p.CharacterName : p.CharacterId).Select(g => g.First())
                     : Enumerable.Empty<RunPlayer>())
        {
            body.AddChild(k.Gap(0, D(12)));
            string character = off.CharacterName.Length > 0 ? off.CharacterName : off.CharacterId;
            body.AddChild(Note(k, Portrait(k, off, true, 26, tip), Loc.Text("WHO_CARRIED.history.note.mod_off", character), inner));
        }
        if (!run.HasInfo)
        {
            body.AddChild(k.Gap(0, D(12)));
            body.AddChild(Note(k, null, Loc.Text("WHO_CARRIED.history.note.no_info"), inner));
        }

        if (!scrolls) body.AddChild(Grow(k));
        else body.AddChild(k.Gap(0, D(8)));
        body.AddChild(OpenButton(k, open, hints));
        body.AddChild(k.Gap(0, D(8)));
        string footer = run.HasInfo
            ? Loc.Text("WHO_CARRIED.history.footer", run.Seed, run.GameBuild, run.ModVersion, run.Mods.ToString(CultureInfo.InvariantCulture))
            : Loc.Text("WHO_CARRIED.history.footer_no_info", run.Seed);
        body.AddChild(Footer(k, footer, inner));
        return pane;
    }

    /// <summary>The result on a plaque, then floor, ascension, length and team damage with the top bar's icons.</summary>
    private static Control Facts(Kit k, RunEntry run)
    {
        HBoxContainer facts = k.Row(D(12));
        Color color = ResultColor(run.Result);
        var plaque = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat box = RecapTheme.Box(RecapTheme.Plaque, k.U(D(20)), color, k.U(D(1.5f)), k.U(D(12)), k.U(D(3)));
        box.ContentMarginBottom = k.U(D(4));
        plaque.AddThemeStyleboxOverride("panel", box);
        plaque.AddChild(k.Caps(ResultWord(run.Result), D(12), color, D(1.9f), bold: true));
        facts.AddChild(Kit.Center(plaque));
        if (run.Result == RunResult.Unreadable) return facts;

        void Fact(string icon, float size, string? value)
        {
            if (value == null) return;
            HBoxContainer fact = k.Row(D(6));
            if (GameArt.Get(icon) is Texture2D art) fact.AddChild(Kit.Center(k.Pic(art, D(size), D(size))));
            fact.AddChild(Kit.Center(T(k, value, 19, RecapTheme.Text, bold: true)));
            facts.AddChild(Kit.Center(fact));
        }
        Fact(GameArt.Floor, 26, run.Floor > 0 ? run.Floor.ToString(CultureInfo.InvariantCulture) : null);
        Fact(GameArt.Ascension, 23, run.Ascension?.ToString(CultureInfo.InvariantCulture));
        string length = RecapTexts.Duration(run.Seconds ?? 0);
        Fact(GameArt.Timer, 25, length.Length > 0 ? length : null);
        Fact(GameArt.Swords, 26, Kit.Num(run.TeamDamage));
        return facts;
    }

    /// <summary>One player under "Damage dealt": rank, portrait, name and character, a bar against the top player, number, share.</summary>
    private static Control Rank(Kit k, RunEntry run, RunPlayer player, int rank, long most, IReadOnlyList<Mate> mates,
                                Action<Control, string, string?> tip)
    {
        const float middle = PaneWidth - 44 - 2 - 16 - 36 - 60 - 40 - 4 * 10;
        HBoxContainer line = k.Row(D(10));
        Label number = T(k, rank.ToString(CultureInfo.InvariantCulture), 16, RecapTheme.Faint, bold: true);
        number.CustomMinimumSize = new Vector2(k.U(D(16)), 0);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        line.AddChild(Kit.Center(number));
        line.AddChild(Kit.Center(Crowned(k, Portrait(k, player, run.HasInfo, 36, tip), 36, rank == 1 && ReferenceEquals(player, run.Top))));

        bool character = run.HasInfo && player.CharacterId.Length > 0;
        Color color = character && player.ColorHex.Length > 0 ? RecapTheme.Accent(player.ColorHex) : RecapTheme.Text;
        VBoxContainer who = k.Column(0);
        who.CustomMinimumSize = new Vector2(k.U(D(middle)), 0);
        string name = HistoryText.Name(player.Name);
        who.AddChild(Tipped(Clip(T(k, name, 17, color, bold: true)), tip, name, Renamed(mates, player)));
        string characterName = player.CharacterName.Length > 0 ? player.CharacterName
            : player.CharacterId.Length == 0 ? Loc.Text("WHO_CARRIED.history.tip.no_character") : player.CharacterId;
        who.AddChild(Clip(T(k, characterName, 14, RecapTheme.Muted)));
        who.AddChild(k.Gap(0, D(5)));
        Panel track = k.Swatch(RecapTheme.Track, D(middle), D(4), D(3));
        float share = Math.Clamp((float)player.Damage / most, 0, 1);
        if (share > 0)
            track.AddChild(k.Swatch(character ? color : RecapTheme.Faint, D(middle) * share, D(4), D(3)));
        who.AddChild(track);
        line.AddChild(Kit.Center(who));

        Label value = T(k, Kit.Num(player.Damage), 17, RecapTheme.Text, bold: true);
        value.CustomMinimumSize = new Vector2(k.U(D(60)), 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        line.AddChild(Kit.Center(value));
        Label part = T(k, Share(player.Damage, run.TeamDamage), 15, RecapTheme.Muted);
        part.CustomMinimumSize = new Vector2(k.U(D(40)), 0);
        part.HorizontalAlignment = HorizontalAlignment.Right;
        line.AddChild(Kit.Center(part));
        return line;
    }

    /// <summary>A note in a faint box, with an optional picture before it.</summary>
    private static Control Note(Kit k, Control? picture, string text, float inner)
    {
        var note = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        note.AddThemeStyleboxOverride("panel", RecapTheme.Box(new Color(1, 1, 1, 0.045f), k.U(D(9)), null, 0, k.U(D(12)), k.U(D(8))));
        HBoxContainer row = k.Row(D(10));
        float width = inner - 24;
        if (picture != null)
        {
            picture.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            row.AddChild(picture);
            width -= 26 + 10;
        }
        row.AddChild(Wrap(T(k, text, 14, RecapTheme.Muted), k, width));
        note.AddChild(row);
        return note;
    }

    /// <summary>The gold button that opens the run, with its Enter key on it (the controller's Confirm glyph in controller mode).</summary>
    private static Button OpenButton(Kit k, Action open, PadHints? hints)
    {
        var button = new Button
        {
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, k.U(D(46))),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        StyleBoxFlat Face(Color fill) => RecapTheme.Box(fill, k.U(D(7)), fill, k.U(D(1.5f)));
        button.AddThemeStyleboxOverride("normal", Face(RecapTheme.Gold));
        button.AddThemeStyleboxOverride("hover", Face(GoldHover));
        button.AddThemeStyleboxOverride("pressed", Face(RecapTheme.Gold.Darkened(0.12f)));
        button.AddThemeStyleboxOverride("hover_pressed", Face(RecapTheme.Gold.Darkened(0.06f)));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

        HBoxContainer face = k.Row(D(10));
        face.Alignment = BoxContainer.AlignmentMode.Center;
        face.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        face.AddChild(Kit.Center(T(k, Loc.Text("WHO_CARRIED.history.open_run"), 20, OnGold, bold: true)));
        var key = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        key.AddThemeStyleboxOverride("panel", RecapTheme.Box(new Color(OnGold, 0.14f), k.U(D(5)), new Color(OnGold, 0.35f), k.U(D(1.5f)), k.U(D(7)), k.U(D(1))));
        key.AddChild(T(k, "Enter", 13, OnGold, bold: true));
        face.AddChild(Kit.Center(key));
        if (hints != null)
        {
            // In controller mode the Enter cap gives way to the Confirm glyph.
            hints.MouseOnly(key);
            if (GameCompat.Confirm is StringName confirm)
            {
                TextureRect glyph = k.Pic(null, D(26), D(26));
                glyph.Visible = false;
                hints.Glyph(glyph, confirm);
                face.AddChild(Kit.Center(glyph));
            }
        }
        button.AddChild(face);
        button.Pressed += open;
        return button;
    }

    private static Control Footer(Kit k, string text, float inner)
    {
        Label footer = Wrap(T(k, text, 13, RecapTheme.Faint), k, inner);
        footer.HorizontalAlignment = HorizontalAlignment.Center;
        return footer;
    }

    private static Control Grow(Kit k)
    {
        Control grow = k.Gap(0, D(8));
        grow.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return grow;
    }

    // ------------------------------------------------------------------ small helpers

    private static Label T(Kit k, string text, float mockSize, Color color, bool bold = false) => k.Text(text, D(mockSize), color, bold);

    /// <summary>Cut with "…" at the width it's given.</summary>
    private static Label Clip(Label label, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.HorizontalAlignment = align;
        return label;
    }

    private static Label Wrap(Label label, Kit k, float mockWidth)
    {
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(k.U(D(mockWidth)), 0);
        return label;
    }

    private static Label Fill(Label label)
    {
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }

    /// <summary>Hands a control to the page's tooltip; it has to take the mouse (and pass clicks on to the row).</summary>
    private static T Tipped<T>(T control, Action<Control, string, string?> tip, string text, string? second) where T : Control
    {
        control.MouseFilter = Control.MouseFilterEnum.Pass;
        tip(control, text, second);
        return control;
    }

    private static string? Renamed(IReadOnlyList<Mate> mates, RunPlayer player) =>
        HistoryList.RenamedTo(mates, player) is string now ? Loc.Text("WHO_CARRIED.history.tip.renamed", now) : null;

    private static FontVariation? _italic;

    /// <summary>The regular font slanted, for "This run can't be read". Rebuilt if the game swaps or frees the font.</summary>
    private static Font? Italic()
    {
        if (RecapTheme.Regular is not Font regular) return null;
        if (_italic == null || !GodotObject.IsInstanceValid(_italic) || _italic.BaseFont != regular)
            _italic = new FontVariation { BaseFont = regular, VariationTransform = new Transform2D(1f, 0.2f, 0f, 1f, 0f, 0f) };
        return _italic;
    }
}
