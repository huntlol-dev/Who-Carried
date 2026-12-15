using System.Globalization;
using Godot;
using WhoCarried.Core;

namespace WhoCarried.UI;

internal enum Ink { None, Soft, Strong }

internal sealed class Kit
{
    private readonly Func<string?, Texture2D?> _icons;

    public Kit(float scale, Func<string?, Texture2D?> icons)
    {
        S = scale;
        _icons = icons;
    }

    public float S { get; }

    public Func<string?, Texture2D?> Icons => _icons;

    public float U(float px) => px * S;

    public Vector2 V(float x, float y) => new(x * S, y * S);

    public int F(float px) => Math.Max(1, (int)MathF.Round(px * S));

    public Texture2D? Icon(string? key)
    {
        try { return Alive(_icons(key)); }
        catch (Exception) { return null; }
    }

    /// <summary>The picture, or null if the game has disposed it (it frees a fight's pictures when the fight ends).</summary>
    public static Texture2D? Alive(Texture2D? texture) => texture != null && GodotObject.IsInstanceValid(texture) ? texture : null;

    public static string Num(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    public Label Text(string text, float size, Color color, bool bold = false, Ink ink = Ink.None, float tracking = 0)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        if (RecapTheme.Tracked(bold, tracking > 0 ? F(tracking) : 0) is Font font) label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", F(size));
        label.AddThemeColorOverride("font_color", color);
        Outline(label, ink);
        return label;
    }

    public Label Strong(string text, float size, Color? color = null) => Text(text, size, color ?? RecapTheme.Text, true, Ink.Strong);

    public Label Caps(string text, float size, Color color, float tracking, bool bold = false) =>
        Text(text.ToUpperInvariant(), size, color, bold, Ink.None, tracking);

    public void Outline(Label label, Ink ink)
    {
        if (ink == Ink.None) return;
        bool strong = ink == Ink.Strong;
        int size = F(strong ? 5 : 3);
        label.AddThemeConstantOverride("outline_size", size);
        label.AddThemeColorOverride("font_outline_color", RecapTheme.Ink);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, strong ? 0.4f : 0.35f));
        label.AddThemeConstantOverride("shadow_offset_x", F(strong ? 2 : 1));
        label.AddThemeConstantOverride("shadow_offset_y", F(strong ? 4 : 2));
        label.AddThemeConstantOverride("shadow_outline_size", size);
    }

    public Label Fit(Label label, float maxWidth, float minSize) => FitScaled(label, U(maxWidth), F(minSize));

    public static Label FitScaled(Label label, float maxWidth, int minSize)
    {
        int size = label.GetThemeFontSize("font_size");
        while (size > minSize && Measure(label) > maxWidth)
        {
            size -= 1;
            label.AddThemeFontSizeOverride("font_size", size);
        }
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.CustomMinimumSize = new Vector2(Math.Min(maxWidth, Measure(label) + 2), label.CustomMinimumSize.Y);
        return label;
    }

    public static float Measure(Label label)
    {
        Font? font = label.GetThemeFont("font");
        int size = label.GetThemeFontSize("font_size");
        float outline = label.GetThemeConstant("outline_size");
        return (font == null ? label.Text.Length * size * 0.5f : font.GetStringSize(label.Text, HorizontalAlignment.Left, -1, size).X) + outline;
    }

    public static Control Tight(Label label)
    {
        var holder = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        holder.AddChild(label);
        Retight(label, holder);
        return holder;
    }

    public static void Retight(Label label, Control holder)
    {
        int size = label.GetThemeFontSize("font_size");
        Font? font = label.GetThemeFont("font");
        float ascent = font?.GetAscent(size) ?? size * 0.93f;
        float capHeight = size * 0.72f;
        float width = Measure(label) + 2;
        label.CustomMinimumSize = new Vector2(width, 0);
        holder.CustomMinimumSize = new Vector2(width, capHeight + size * 0.14f);
        label.Position = new Vector2(0, capHeight - ascent);
    }

    public HBoxContainer Row(float gap)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", (int)MathF.Round(U(gap)));
        return row;
    }

    public VBoxContainer Column(float gap)
    {
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", (int)MathF.Round(U(gap)));
        return column;
    }

    public Control Gap(float width, float height) =>
        new() { CustomMinimumSize = V(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };

    public static Control Fill() =>
        new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };

    public static T Center<T>(T control) where T : Control
    {
        control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return control;
    }

    public T At<T>(T control, float x, float y, float width = -1, float height = -1) where T : Control
    {
        control.Position = V(x, y);
        if (width >= 0 || height >= 0)
        {
            Vector2 size = new(width >= 0 ? U(width) : control.Size.X, height >= 0 ? U(height) : control.Size.Y);
            control.Size = size;
            control.CustomMinimumSize = size;
        }
        return control;
    }

    public Control Box(float width, float height) =>
        new() { Size = V(width, height), CustomMinimumSize = V(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };

    public TextureRect Pic(Texture2D? texture, float width, float height, Color? tint = null)
    {
        // Ignore the texture's own size before sizing: otherwise the rect can't be made smaller than the texture.
        var rect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = Alive(texture),
            CustomMinimumSize = V(width, height),
            Size = V(width, height),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        if (tint is Color c) rect.SelfModulate = c;
        return rect;
    }

    public TextureRect Stretch(Texture2D? texture, float width, float height, Color? tint = null)
    {
        TextureRect rect = Pic(texture, width, height, tint);
        rect.StretchMode = TextureRect.StretchModeEnum.Scale;
        return rect;
    }

    private static Shader? _tintShader;

    public TextureRect Dyed(Texture2D? texture, float width, float height, Color color)
    {
        _tintShader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec4 tint : source_color = vec4(1.0);
                void fragment() {
                    vec4 f = texture(TEXTURE, UV);
                    float a = f.a;
                    vec3 co = a * (1.0 - a) * tint.rgb + a * a * f.rgb * tint.rgb + (1.0 - a) * a * f.rgb;
                    float ao = 2.0 * a - a * a;
                    COLOR = vec4(ao > 0.0 ? co / ao : vec3(0.0), ao * COLOR.a);
                }
                """,
        };
        TextureRect rect = Stretch(texture, width, height);
        var material = new ShaderMaterial { Shader = _tintShader };
        material.SetShaderParameter("tint", color);
        rect.Material = material;
        return rect;
    }

    public Control Cover(Texture2D? texture, float width, float height, float focusY = 0.5f, float zoom = 1)
    {
        Control box = Box(width, height);
        texture = Alive(texture);
        if (texture == null) return box;
        // Held by a hidden picture node and read back at each draw: the game may dispose our handle to the texture
        // after a fight, but the node keeps the picture itself alive and hands out a fresh handle.
        var keep = new TextureRect { Texture = texture, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddChild(keep);
        box.Draw += () =>
        {
            if (Alive(keep.Texture) is not Texture2D picture) return;
            Vector2 size = box.Size, source = picture.GetSize();
            if (PictureFit.Place(size.X, size.Y, source.X, source.Y, zoom, focusY) is not PictureFit.Placement place) return;
            foreach (PictureFit.Placement piece in PictureFit.Spread(place, size.X))
                box.DrawTextureRectRegion(picture, ToRect(piece.Dest), ToRect(piece.Source));
        };
        box.Resized += box.QueueRedraw;
        return box;
    }

    private static Rect2 ToRect(PictureFit.Rect r) => new(r.X, r.Y, r.W, r.H);

    private static Shader? _cutShader;

    public T Cut<T>(T control, float top, float bottom) where T : Control
    {
        _cutShader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec2 size = vec2(1.0);
                uniform float top = 0.0;
                uniform float bottom = 0.0;
                varying vec2 at;
                void vertex() { at = VERTEX; }
                void fragment() {
                    float x = at.x, y = at.y, r = size.x - at.x, b = size.y - at.y;
                    float outside = max(max(top - (x + y), top - (r + y)), max(bottom - (x + b), bottom - (r + b))) * 0.7071;
                    COLOR.a *= clamp(0.5 - outside, 0.0, 1.0);
                }
                """,
        };
        var material = new ShaderMaterial { Shader = _cutShader };
        material.SetShaderParameter("top", U(top));
        material.SetShaderParameter("bottom", U(bottom));
        material.SetShaderParameter("size", control.Size);
        control.Resized += () => material.SetShaderParameter("size", control.Size);
        control.Material = material;
        return control;
    }

    public static Control Stroke(Vector2[] points, bool closed, Color color, float width)
    {
        Vector2[] path = closed ? FromMidEdge(points) : points;
        var stroke = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        stroke.Draw += () => stroke.DrawPolyline(path, color, width, antialiased: true);
        return stroke;
    }

    public static Vector2[] FromMidEdge(IReadOnlyList<Vector2> points)
    {
        Vector2 mid = (points[^1] + points[0]) / 2;
        return points.Prepend(mid).Append(mid).ToArray();
    }

    public static Vector2[] RoundBox(float x, float y, float w, float h, float radius, int steps = 6)
    {
        var p = new List<Vector2>();
        void Arc(float cx, float cy, float from)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.DegToRad(from + 90f * i / steps);
                p.Add(new Vector2(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius));
            }
        }
        Arc(x + radius, y + radius, 180);
        Arc(x + w - radius, y + radius, 270);
        Arc(x + w - radius, y + h - radius, 0);
        Arc(x + radius, y + h - radius, 90);
        return p.ToArray();
    }

    private static Shader? _lumaShader;

    public TextureRect Tinted(Texture2D? texture, float width, float height, Color color, float gain = 1)
    {
        _lumaShader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform vec4 tint : source_color = vec4(1.0);
                uniform float gain = 1.0;
                void fragment() {
                    vec4 f = texture(TEXTURE, UV);
                    float l = dot(f.rgb, vec3(0.299, 0.587, 0.114));
                    COLOR = vec4(clamp(tint.rgb * l * gain, 0.0, 1.0), f.a * COLOR.a);
                }
                """,
        };
        TextureRect rect = Stretch(texture, width, height);
        var material = new ShaderMaterial { Shader = _lumaShader };
        material.SetShaderParameter("tint", color);
        material.SetShaderParameter("gain", gain);
        rect.Material = material;
        return rect;
    }

    public TextureRect Glow(Color inner, Color outer, float width, float height, Vector2? center = null)
    {
        var gradient = new Gradient();
        gradient.SetColor(0, inner);
        gradient.SetColor(1, outer);
        Vector2 from = center ?? new Vector2(0.5f, 0.55f);
        return new TextureRect
        {
            Texture = new GradientTexture2D
            {
                Gradient = gradient, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = from, FillTo = from + new Vector2(0.5f, 0.5f),
                Width = 128, Height = 128,
            },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Size = V(width, height),
            CustomMinimumSize = V(width, height),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    public Control Medal(BadgeInfo badge, float size)
    {
        Control holder = Box(size, size);
        Texture2D? rim = Icon(badge.BaseKey), picture = Icon(badge.IconKey);
        if (rim == null && picture == null)
        {
            holder.AddChild(Swatch(RecapTheme.MedalColor(badge.Rarity), size, size, size / 2));
            return holder;
        }
        if (rim != null) holder.AddChild(Pic(rim, size, size));
        if (picture != null) holder.AddChild(At(Pic(picture, size * 0.72f, size * 0.72f), size * 0.14f, size * 0.14f));
        return holder;
    }

    public Control Thumb(string? artKey, string kind, float width, float height, float ring = 2.5f)
    {
        Texture2D? art = Icon(artKey);
        bool portrait = art != null && artKey != null && artKey.StartsWith(SourceArt.Card, StringComparison.Ordinal);
        return ThumbOf(art, portrait, RecapTheme.SourceColor(kind), width, height, ring);
    }

    public Control ThumbOf(Texture2D? art, bool cover, Color ring, float width, float height, float ringWidth = 2.5f)
    {
        var frame = new Panel { CustomMinimumSize = V(width, height), Size = V(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat box = RecapTheme.Box(RecapTheme.Inset, U(5), ring, U(ringWidth));
        box.SetExpandMarginAll(U(ringWidth));
        box.ShadowColor = new Color(0, 0, 0, 0.45f);
        box.ShadowSize = F(4);
        box.ShadowOffset = new Vector2(0, U(3));
        frame.AddThemeStyleboxOverride("panel", box);
        if (art != null && cover)
            frame.AddChild(Cover(art, width, height, 0.35f));
        else if (art != null)
            frame.AddChild(At(Pic(art, width * 0.7f, height * 0.7f), width * 0.15f, height * 0.15f));
        else
            frame.AddChild(At(Pic(GameArt.Get(GameArt.Cards), width * 0.7f, height * 0.7f, new Color(1, 1, 1, 0.6f)), width * 0.15f, height * 0.15f));
        return frame;
    }

    public Panel Swatch(Color color, float width, float height, float radius)
    {
        var swatch = new Panel { CustomMinimumSize = V(width, height), Size = V(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };
        swatch.AddThemeStyleboxOverride("panel", RecapTheme.Box(color, U(radius)));
        return swatch;
    }

    public void StyleScroll(ScrollContainer scroll)
    {
        var bar = scroll.GetVScrollBar();
        if (GameArt.Get(GameArt.ScrollTrack) is not Texture2D track) return;
        var rail = new StyleBoxTexture { Texture = track, ContentMarginLeft = U(6), ContentMarginRight = U(6) };
        bar.AddThemeStyleboxOverride("scroll", rail);
        bar.AddThemeStyleboxOverride("scroll_focus", rail);
        void Grip(string state, string color)
        {
            var grip = RecapTheme.Box(new Color(color), U(5), new Color("582f18"), U(1), U(6), U(10));
            bar.AddThemeStyleboxOverride(state, grip);
        }
        Grip("grabber", "b77c34");
        Grip("grabber_highlight", "ffce69");
        Grip("grabber_pressed", "ffe4a1");
        if (GameArt.Get(GameArt.ScrollGem) is not Texture2D gem) return;
        var jewel = Pic(gem, 20, 20);
        bar.AddChild(jewel);
        void Place()
        {
            double range = bar.MaxValue - bar.MinValue;
            double fraction = range <= bar.Page ? 0 : (bar.Value - bar.MinValue) / (range - bar.Page);
            float travel = Math.Max(0, bar.Size.Y - U(20));
            float thumb = range > 0 ? travel * (float)(bar.Page / range) : 0;
            jewel.Position = new Vector2((bar.Size.X - jewel.Size.X) / 2,
                thumb / 2 + (travel - thumb) * (float)Math.Clamp(fraction, 0, 1));
        }
        bar.ValueChanged += _ => Place();
        bar.Changed += Place;
        bar.Resized += Place;
        Place();
    }

    public MarginContainer Section(float padX, float padY)
    {
        var section = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        section.AddThemeConstantOverride("margin_left", F(padX));
        section.AddThemeConstantOverride("margin_right", F(padX));
        section.AddThemeConstantOverride("margin_top", F(padY));
        section.AddThemeConstantOverride("margin_bottom", F(padY));
        return section;
    }

    public StyleBoxFlat TipBox(float padX = 16, float padY = 12, Color? edge = null, float alpha = 0.92f)
    {
        StyleBoxFlat box = RecapTheme.Box(new Color(RecapTheme.Tip, alpha), U(10), edge ?? RecapTheme.TipEdge, U(2), U(padX), U(padY));
        box.ShadowColor = new Color(0, 0, 0, 0.4f);
        box.ShadowSize = F(14);
        box.ShadowOffset = new Vector2(0, U(8));
        return box;
    }

    public PanelContainer Tip(float padX = 16, float padY = 12, Color? edge = null, float alpha = 0.92f)
    {
        var tip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBox box = TipBox(padX, padY, edge, alpha);
        if (alpha >= 0.97f && edge == null && GameArt.Get(GameArt.HoverTip) is Texture2D texture)
            box = new StyleBoxTexture
            {
                Texture = texture, TextureMarginLeft = 18, TextureMarginRight = 18,
                TextureMarginTop = 18, TextureMarginBottom = 18,
                ContentMarginLeft = U(padX + 4), ContentMarginRight = U(padX + 6),
                ContentMarginTop = U(padY + 2), ContentMarginBottom = U(padY + 6)
            };
        tip.AddThemeStyleboxOverride("panel", box);
        return tip;
    }

    public HBoxContainer Heading(string title, Texture2D? icon, string? note = null, float size = 22)
    {
        HBoxContainer row = Row(10);
        if (icon != null) row.AddChild(Center(Pic(icon, size * 1.27f, size * 1.27f)));
        row.AddChild(Center(Text(title, size, RecapTheme.Gold, true, Ink.Soft)));
        if (!string.IsNullOrEmpty(note)) row.AddChild(Center(Text(note, size * 0.68f, RecapTheme.Muted)));
        return row;
    }

    public HBoxContainer Who(string name, string? iconKey, Color color, float size = 17)
    {
        HBoxContainer row = Row(8);
        if (Icon(iconKey) is Texture2D icon) row.AddChild(Center(Pic(icon, size * 1.3f, size * 1.3f)));
        row.AddChild(Center(Text(name, size, color, true, Ink.Soft)));
        return row;
    }
}
