using Godot;
using WhoCarried.Core;
using WhoCarried.Game;

namespace WhoCarried.UI;

internal static class HewnStone
{
    public const float SlabHeight = 42;

    private static readonly Dictionary<HewnStoneArt.Palette, ImageTexture?> Stones = new();

    private static ImageTexture? Texture(HewnStoneArt.Palette palette)
    {
        // The game disposes textures it unloads; a dead handle has to be redrawn like GameArt re-looks-up its own.
        if (Stones.TryGetValue(palette, out ImageTexture? stone) && (stone == null || GodotObject.IsInstanceValid(stone))) return stone;
        try
        {
            stone = HewnStoneArt.Draw(palette) is HewnStoneArt.Result tile
                ? ImageTexture.CreateFromImage(Image.CreateFromData(tile.Width, tile.Height, false, Image.Format.Rgba8, tile.Pixels))
                : null;
        }
        catch (Exception e)
        {
            stone = null;
            Tracker.LogError("drawing the button stone (a plain box instead)", e);
        }
        Stones[palette] = stone;
        return stone;
    }

    /// <summary>
    /// The stone as a style box. TextureMargin is in texture pixels and must not be scaled — that is the whole point
    /// of a nine-slice, and dropping it is what made the old buttons stretch. ContentMargin is on screen, so it is.
    /// </summary>
    private static StyleBox Box(Kit k, Color tint, HewnStoneArt.Palette palette)
    {
        if (palette == HewnStoneArt.Palette.Default && GameArt.Get(GameArt.ShowAction) is Texture2D ribbon)
            return new StyleBoxTexture
            {
                Texture = ribbon, ModulateColor = tint,
                ContentMarginLeft = k.U(19), ContentMarginRight = k.U(19),
                ContentMarginTop = k.U(6), ContentMarginBottom = k.U(8),
            };
        if (Texture(palette) is Texture2D stone)
            return new StyleBoxTexture
            {
                Texture = stone,
                ModulateColor = tint,
                TextureMarginLeft = HewnStoneArt.Margin,
                TextureMarginRight = HewnStoneArt.Margin,
                TextureMarginTop = HewnStoneArt.Margin,
                TextureMarginBottom = HewnStoneArt.Margin,
                ContentMarginLeft = k.U(18),
                ContentMarginRight = k.U(18),
                ContentMarginTop = k.U(6),
                ContentMarginBottom = k.U(8),
            };
        Color edge = palette == HewnStoneArt.Palette.Default ? RecapTheme.Gold : RecapTheme.Muted;
        return RecapTheme.Box(RecapTheme.Table, k.U(4), edge, k.U(2), k.U(18), k.U(7));
    }

    public static Button Slab(Kit k, string text, float height, HewnStoneArt.Palette? palette = null)
    {
        HewnStoneArt.Palette stone = palette ?? HewnStoneArt.Palette.Default;
        var button = new Button
        {
            Text = text,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            FocusMode = Control.FocusModeEnum.None,
            // Nothing is in the icon slot in mouse mode; PadHints puts the controller glyph there. Pinning its width is
            // what stops it inflating the button's height, the defect the old Save image button had. The IconMaxWidth
            // property isn't on this Godot binding, but its theme constant is — and ExpandIcon, the other way round,
            // reserves the space and then draws the glyph into nothing.
            ExpandIcon = false,
            CustomMinimumSize = new Vector2(0, k.U(height)),
        };
        if (RecapTheme.Bold is Font font) button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", k.F(19));
        button.AddThemeConstantOverride("icon_max_width", (int)k.F(26));
        button.AddThemeConstantOverride("h_separation", k.F(11));
        button.AddThemeConstantOverride("outline_size", k.F(3));
        button.AddThemeColorOverride("font_outline_color", RecapTheme.Ink);
        button.AddThemeColorOverride("font_color", RecapTheme.Text);
        button.AddThemeColorOverride("font_hover_color", new Color("ffea97"));
        button.AddThemeColorOverride("font_pressed_color", RecapTheme.Muted);
        button.AddThemeColorOverride("font_hover_pressed_color", RecapTheme.Text);
        button.AddThemeStyleboxOverride("normal", Box(k, new Color(1, 1, 1), stone));
        button.AddThemeStyleboxOverride("hover", Box(k, new Color(1.12f, 1.12f, 1.12f), stone));
        button.AddThemeStyleboxOverride("pressed", Box(k, new Color(0.78f, 0.78f, 0.78f), stone));
        button.AddThemeStyleboxOverride("hover_pressed", Box(k, new Color(0.9f, 0.9f, 0.9f), stone));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.Size = new Vector2(button.GetCombinedMinimumSize().X, k.U(height));
        return button;
    }

    public const float ShadowDrop = 3;

    public static Panel Shadow(Kit k, Control control, float drop = ShadowDrop)
    {
        var shadow = new Panel
        {
            Position = control.Position + k.V(0, drop),
            Size = control.Size,
            CustomMinimumSize = control.Size,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        shadow.AddThemeStyleboxOverride("panel", Box(k, new Color(0.08f, 0.1f, 0.13f, 0.75f), HewnStoneArt.Palette.Default));
        control.Resized += () =>
        {
            if (!GodotObject.IsInstanceValid(shadow)) return;
            shadow.Size = control.Size;
            shadow.CustomMinimumSize = control.Size;
        };
        return shadow;
    }

    public static void Lift(Button button, Kit k, Func<Vector2>? rest = null)
    {
        Vector2 now = button.Position;
        rest ??= () => now;
        bool down = false, hovering = false;
        void Place(float y) => button.Position = rest() + k.V(0, y);
        button.MouseEntered += () => { hovering = true; Place(down ? 2 : -2); };
        button.MouseExited += () => { hovering = false; Place(0); };
        button.ButtonDown += () => { down = true; Place(2); };
        button.ButtonUp += () => { down = false; Place(hovering ? -2 : 0); };
    }

    public enum CapLook { Bound, Listening, Unbound }

    public static Button Cap(Kit k, string text)
    {
        var cap = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = k.V(38, 30) };
        if (RecapTheme.Bold is Font font) cap.AddThemeFontOverride("font", font);
        cap.AddThemeFontSizeOverride("font_size", k.F(16));
        cap.AddThemeConstantOverride("outline_size", k.F(2));
        cap.AddThemeColorOverride("font_outline_color", RecapTheme.Ink);
        Dress(cap, k, CapLook.Bound);
        return cap;
    }

    public static void Dress(Button cap, Kit k, CapLook look)
    {
        Color face = look == CapLook.Bound ? new Color("1f2d3a") : new Color("121b25");
        Color edge = look == CapLook.Listening ? RecapTheme.Gold : RecapTheme.Ink;
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
        {
            StyleBoxFlat box = RecapTheme.Box(face, k.U(4), edge, k.U(2), k.U(8), k.U(3));
            box.BorderWidthBottom = Math.Max(2, k.F(4));
            cap.AddThemeStyleboxOverride(state, box);
        }
        cap.AddThemeColorOverride("font_color", look == CapLook.Bound ? RecapTheme.Text : RecapTheme.Faint);
        cap.AddThemeColorOverride("font_hover_color", RecapTheme.Gold);
        cap.AddThemeColorOverride("font_pressed_color", RecapTheme.Gold);
    }

    public static Button Back(Kit k, string label, Action go)
    {
        var back = Word(k, label);
        back.Name = "BackToOverview";
        back.Flat = false;
        back.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        back.Size = k.V(Math.Max(170, back.GetCombinedMinimumSize().X / k.S + 64), 64);
        if (GameArt.Get(GameArt.BackRibbon) is Texture2D ribbon)
        {
            StyleBoxTexture Face(float brightness) => new()
            {
                Texture = ribbon, ModulateColor = new Color(brightness, brightness, brightness),
                ContentMarginLeft = k.U(44), ContentMarginRight = k.U(20)
            };
            back.AddThemeStyleboxOverride("normal", Face(1));
            back.AddThemeStyleboxOverride("hover", Face(1.25f));
            back.AddThemeStyleboxOverride("pressed", Face(0.8f));
            back.AddThemeStyleboxOverride("hover_pressed", Face(0.8f));
        }
        back.AddChild(k.At(k.Pic(GameArt.Get(GameArt.BackArrow), 30, 30), 18, 17));
        back.Pressed += go;
        return back;
    }

    public static Button Word(Kit k, string text)
    {
        var word = new Button { Text = text, Flat = true, FocusMode = Control.FocusModeEnum.None };
        if (RecapTheme.Bold is Font font) word.AddThemeFontOverride("font", font);
        word.AddThemeFontSizeOverride("font_size", k.F(19));
        word.AddThemeConstantOverride("outline_size", k.F(3));
        word.AddThemeColorOverride("font_outline_color", RecapTheme.Ink);
        word.AddThemeColorOverride("font_color", RecapTheme.Text);
        word.AddThemeColorOverride("font_hover_color", RecapTheme.Gold);
        word.AddThemeColorOverride("font_pressed_color", RecapTheme.Muted);
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
            word.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        return word;
    }
}
