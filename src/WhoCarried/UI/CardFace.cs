using Godot;
using WhoCarried.Core;

namespace WhoCarried.UI;

/// <summary>What goes on a card. Sizes are design pixels; everything inside scales with <see cref="Width"/>.</summary>
/// <param name="Portrait">Art cropped into the picture window (a character's select-screen portrait).</param>
/// <param name="Art">An icon shown on a glow of the card's colour instead of a portrait (award cards).</param>
/// <param name="Gem">The energy gem; null draws the colourless gem tinted with the card's colour.</param>
/// <param name="GemText">Shown in the gem (the rank); <paramref name="GemFace"/> shows a character icon instead.</param>
/// <param name="Plaque">The type line under the picture (the headline award, or the winner's name); "" for none.</param>
/// <param name="FoilAt">Holds the foil sheen still at this point of its sweep (0–1) instead of animating (the saved image).</param>
internal sealed record CardSpec(float Width, Color Color, string Banner, Texture2D? Portrait = null, Texture2D? Art = null,
                                Texture2D? Gem = null, string GemText = "", Texture2D? GemFace = null, string Plaque = "",
                                bool Foil = false, bool Glow = false, IReadOnlyList<BadgeInfo>? Badges = null, float FoilAt = -1);

/// <summary>
/// A player (or an award) as one of the game's cards, drawn in neon lines of their colour with the game card's cut
/// corners: portrait under the game's card ribbon,
/// the energy gem with their rank, a type plaque, a text box the caller fills, and their game badges along the bottom
/// edge. The leader's card is foil. Parts that change live (rank, plaque, badges) have setters.
/// </summary>
internal sealed class CardFace
{
    /// <summary>Height over width, like the game's cards. The card's shape lives in <see cref="HandLayout"/>.</summary>
    public const float Aspect = HandLayout.Aspect;

    /// <summary>How far the portrait is zoomed: 1 fills the picture window (cropping), 0 shows all of it.</summary>
    public const float PortraitZoom = 0.575f;

    /// <summary>
    /// The picture window, as shares of the card's width (X, W) and height (Y, H): from behind the banner's band down to
    /// just above the text box. The same width as the text box.
    /// </summary>
    private const float PicX = 0.09f, PicY = 0.0546f, PicW = 0.81f, PicH = 0.4684f;

    /// <summary>The text box, as shares of the card's height (where the game's ancient frame had its own).</summary>
    private const float TextY = 0.5525f, TextH = 0.3707f;

    /// <summary>The card's rounded edge, as shares of its width (both sides) and height (top, bottom).</summary>
    private const float EdgeX = 0.0632f, EdgeY = 0.0208f, EdgeBottom = 0.0162f;

    /// <summary>The banner's band, top and bottom, as shares of the card's height: the name sits in it.</summary>
    private const float BandTop = 0.0178f, BandBottom = 0.102f;

    /// <summary>How far the name sits above the middle of the band, in ems.</summary>
    private const float NameLift = 0.25f;

    /// <summary>How far the cut corners reach along each edge, in ems, like the game's card parts.</summary>
    private const float CutEms = 0.8f;

    /// <summary>Where the plaque and the corner count hang from: just above the picture's lower edge.</summary>
    private const float PicHook = PicY + PicH - 0.025f;

    /// <summary>The corner count's padding, in ems (its border is drawn inside it).</summary>
    private const float TallyPadX = 0.32f, TallyPadY = 0.18f;

    private readonly Kit _k;
    private readonly float _w, _h, _em;
    private readonly Label _gemText;
    private readonly PanelContainer _plaque;
    private readonly Label _plaqueText;
    private readonly PanelContainer _tally;
    private readonly TextureRect _tallyIcon;
    private readonly Label _tallyText;
    private readonly Control _tallyHolder;
    private readonly Label _banner;
    private readonly float _bannerWidth;
    private readonly HBoxContainer _badges;
    private readonly Control? _foil, _glow;
    private Control? _glowPanel;
    private string _shownBadges = "";

    public CardFace(Kit k, CardSpec spec)
    {
        _k = k;
        _w = spec.Width;
        _h = spec.Width * Aspect;
        _em = spec.Width / HandLayout.EmsAcross;
        Color c = spec.Color;
        Root = k.Box(_w, _h);
        // Tilts turn round a point below the card, so a fanned hand spreads from one wrist.
        Root.PivotOffset = k.V(_w / 2, _h * HandLayout.PivotDown);

        Root.AddChild(Shadow(spec.Glow));
        _glow = spec.Glow ? _glowPanel : null;

        // The picture window, as on the game's cards: it runs up behind the banner, which is its top edge, and its
        // outline is only the sides and the bottom, with the bottom corners cut off.
        float px = _w * PicX, py = _h * PicY, pw = _w * PicW, ph = _h * PicH, cut = _em * CutEms;
        if (spec.Art != null)
        {
            Root.AddChild(k.At(k.Cut(k.Glow(c.Lerp(Colors.White, 0.1f), c.Lerp(new Color("0b0f16"), 0.65f), pw, ph), 0, cut), px, py));
            // Centred in the part of the window the banner leaves showing.
            float icon = pw * 0.46f, shown = _h * BandBottom;
            Root.AddChild(k.At(k.Pic(spec.Art, icon, icon), px + (pw - icon) / 2, shown + (py + ph - shown - icon) / 2 + ph * 0.02f));
        }
        else
        {
            // Zoomed out partway, so more of the portrait shows; its outer parts stretch to fill the window's width.
            Root.AddChild(k.At(k.Cut(k.Cover(spec.Portrait, pw, ph, 0.18f, PortraitZoom), 0, cut), px, py));
        }

        // The neon lines in the card's colour: the card's rounded edge, the picture's sides and bottom, and the text
        // box with cut corners and a dark wash of the colour.
        float line = Math.Max(1.2f, _em * 0.08f);
        Vector2[] edge = Kit.RoundBox(_w * EdgeX, _h * EdgeY, _w * (1 - 2 * EdgeX), _h * (1 - EdgeY - EdgeBottom), _em * 0.8f);
        Vector2[] picture = Kit.CutBox(px, py, pw, ph, 0, cut);
        picture = picture.Skip(1).Concat(picture.Take(1)).ToArray(); // open at the top: from the top right, round the bottom, to the top left
        Vector2[] text = Kit.CutBox(px, _h * TextY, pw, _h * TextH, cut, cut);
        Root.AddChild(k.Neon(edge, closed: true, c, line));
        Root.AddChild(k.Neon(text, closed: true, c, line, fill: new Color(c.R * 0.29f, c.G * 0.29f, c.B * 0.29f, 0.84f)));
        Root.AddChild(k.Neon(picture, closed: false, c, line));
        if (spec.Foil)
        {
            _foil = Foil(new[] { (edge, true), (text, true), (picture, false) }, line, spec.FoilAt);
            Root.AddChild(_foil);
        }

        // The game's card ribbon in a deep shade of the card's colour; its band closes the picture's top.
        float bx = -_w * 0.0487f, by = -_h * 0.0107f, bw = _w * 1.0953f, bh = _h * 0.2017f;
        Root.AddChild(k.At(k.Tinted(GameArt.Get(GameArt.CardBanner), bw, bh, c, 0.72f), bx, by));
        _banner = k.Strong(spec.Banner, _em * 1.55f);
        _banner.HorizontalAlignment = HorizontalAlignment.Center;
        _banner.VerticalAlignment = VerticalAlignment.Center;
        _bannerWidth = bw;
        // Centred in the band, then lifted a little: the outlined capitals read low in the middle of it.
        Root.AddChild(k.At(_banner, bx, _h * BandTop - _em * NameLift, bw, _h * (BandBottom - BandTop)));
        FitBanner();

        // The type plaque sits on the picture's lower edge.
        _plaque = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        StyleBoxFlat plaqueBox = RecapTheme.Box(RecapTheme.Plaque, k.U(_em * 0.8f), RecapTheme.Gold, k.U(Math.Max(1.2f, _em * 0.12f)),
            k.U(_em * 0.9f), k.U(_em * 0.12f));
        plaqueBox.CornerDetail = 1; // pointed ends: the corners cut at an angle, like the card's boxes
        _plaque.AddThemeStyleboxOverride("panel", plaqueBox);
        float plaqueSize = Math.Max(_em * 0.75f, 11);
        _plaqueText = k.Caps(spec.Plaque, plaqueSize, RecapTheme.Gold, plaqueSize * 0.1f, bold: true);
        _plaque.AddChild(_plaqueText);
        Root.AddChild(_plaque);
        SetPlaque(spec.Plaque);

        // A small count on the picture's lower-left corner (a player's deaths). The left, because in a fanned hand the
        // next card covers each card's right side; above the plaque's row, so a long award can't run into it.
        _tally = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _tally.AddThemeStyleboxOverride("panel", RecapTheme.Box(new Color(RecapTheme.Plaque, 0.92f), k.U(_em * 0.8f),
            RecapTheme.TallyEdge, k.U(Math.Max(1.2f, _em * 0.09f)), k.U(_em * TallyPadX), k.U(_em * TallyPadY)));
        HBoxContainer tally = k.Row(_em * 0.2f);
        _tallyIcon = k.Pic(null, _em, _em);
        tally.AddChild(Kit.Center(_tallyIcon));
        _tallyText = k.Text("", _em * 0.92f, RecapTheme.TallyText, true, Ink.Soft);
        _tallyHolder = Kit.Tight(_tallyText);
        tally.AddChild(Kit.Center(_tallyHolder));
        _tally.AddChild(tally);
        Root.AddChild(_tally);

        Body = k.Column(0);
        Body.Alignment = BoxContainer.AlignmentMode.Center;
        Root.AddChild(k.At(Body, _w * 0.11f, _h * 0.55f, _w * 0.78f, _h * 0.38f));

        // The gem overhangs the top-left corner.
        float gem = _em * HandLayout.GemSize;
        Control gemBox = k.At(k.Box(gem, gem), _em * HandLayout.GemLeft, _em * HandLayout.GemTop);
        Texture2D? gemTexture = spec.Gem ?? GameArt.Get(GameArt.Energy);
        TextureRect gemPic = k.Pic(gemTexture, gem, gem, spec.Gem == null ? RecapTheme.Accent(c.ToHtml(false)) : null);
        gemBox.AddChild(gemPic);
        if (spec.GemFace != null) gemBox.AddChild(k.At(k.Pic(spec.GemFace, gem * 0.64f, gem * 0.64f), gem * 0.18f, gem * 0.18f));
        _gemText = k.Strong(spec.GemText, _em * 1.9f);
        _gemText.HorizontalAlignment = HorizontalAlignment.Center;
        _gemText.VerticalAlignment = VerticalAlignment.Center;
        gemBox.AddChild(k.At(_gemText, 0, _em * 0.1f, gem, gem));
        Root.AddChild(gemBox);

        _badges = k.Row(_em * 0.12f);
        Root.AddChild(_badges);
        SetBadges(spec.Badges ?? Array.Empty<BadgeInfo>());
    }

    /// <summary>The card itself, sized (Width × Width·1.41) with its pivot set for tilting.</summary>
    public Control Root { get; }

    /// <summary>The text box: add the card's lines here; they stack centred.</summary>
    public VBoxContainer Body { get; }

    /// <summary>The card's em (design pixels): text sizes on the card are multiples of it, like the mockups.</summary>
    public float Em => _em;

    public void SetGemText(string text) => _gemText.Text = text;

    private Vector2 _home;
    private float _homeScale = 1, _homeRotation;
    private bool _lifted;

    /// <summary>Puts the card in its place on the table (screen units), gliding there when <paramref name="animate"/>.</summary>
    public void MoveTo(Vector2 position, float rotation, float scale, bool animate)
    {
        _home = position;
        _homeScale = scale;
        _homeRotation = rotation;
        (Vector2 at, Vector2 size) = Lifted();
        if (animate && Root.IsInsideTree())
        {
            Anim.To(Root, "position", at);
            Anim.To(Root, "rotation", rotation);
            Anim.To(Root, "scale", size);
        }
        else
        {
            Root.Position = at;
            Root.Rotation = rotation;
            Root.Scale = size;
        }
    }

    /// <summary>The card rises a little and grows when the mouse is over it, like a card in hand.</summary>
    public void LiftOnHover()
    {
        Root.MouseFilter = Control.MouseFilterEnum.Pass;
        _home = Root.Position;
        _homeRotation = Root.Rotation;
        // The dev preview ignores the real, idle cursor; the controller still lifts cards there.
        Root.MouseEntered += () => { if (!Climb.IgnoreHover) SetLifted(true); };
        Root.MouseExited += () => { if (!Climb.IgnoreHover) SetLifted(false); };
    }

    /// <summary>Lifts the card or sets it back down: mouse hover, or the controller selecting it.</summary>
    public void SetLifted(bool on)
    {
        if (_lifted == on) return;
        _lifted = on;
        (Vector2 at, Vector2 size) = Lifted();
        Anim.To(Root, "position", at);
        Anim.To(Root, "scale", size);
    }

    /// <summary>Where the card sits and how big, lifted or not (hovering: see HandLayout.Hovered).</summary>
    private (Vector2 Position, Vector2 Scale) Lifted()
    {
        if (!_lifted) return (_home, new Vector2(_homeScale, _homeScale));
        (float dx, float dy) = HandLayout.HoverShift(_w, Mathf.RadToDeg(_homeRotation), _homeScale);
        float s = _homeScale * HandLayout.HoverGrow;
        return (_home + _k.V(dx, dy), new Vector2(s, s));
    }

    /// <summary>The leader's card is foil and glows; the others are plain (for cards built with foil and glow).</summary>
    public void SetLeader(bool leader)
    {
        if (_foil != null) _foil.Visible = leader;
        if (_glow != null) _glow.Visible = leader;
    }

    public void SetBanner(string text)
    {
        _banner.Text = text;
        FitBanner();
    }

    public void SetPlaque(string text)
    {
        _plaqueText.Text = text.ToUpperInvariant();
        _plaque.Visible = text.Length > 0;
        // Centred by hand: a container only learns its size after layout, too late for the first frame.
        float width = Kit.Measure(_plaqueText) + 2 * _k.U(_em * 0.9f) + 2 * _k.U(Math.Max(1.2f, _em * 0.12f));
        _plaque.Size = Vector2.Zero;
        _plaque.Position = new Vector2((_k.U(_w) - width) / 2, _k.U(_h * PicHook) - _k.U(_em * 0.2f));
    }

    /// <summary>The count in the picture's lower-left corner, with its icon; "" hides it.</summary>
    public void SetTally(Texture2D? icon, string text)
    {
        _tallyIcon.Texture = Kit.Alive(icon);
        _tallyText.Text = text;
        Kit.Retight(_tallyText, _tallyHolder);
        _tally.Visible = text.Length > 0;
        // Placed by hand, like the plaque. The icon is its tallest part, so its height is known before layout.
        float height = _k.U(_em) + 2 * _k.U(_em * TallyPadY);
        float bottom = _k.U(_h * PicHook) - _k.U(_em * 0.45f);
        _tally.Size = Vector2.Zero;
        _tally.Position = new Vector2(_k.U(_w * PicX + _em * 0.45f), bottom - height);
    }

    public void SetBadges(IReadOnlyList<BadgeInfo> badges)
    {
        string signature = string.Join(",", badges.Select(b => b.Id + b.Rarity));
        if (signature == _shownBadges) return;
        _shownBadges = signature;
        foreach (Node child in _badges.GetChildren())
        {
            _badges.RemoveChild(child);
            child.QueueFree();
        }
        float medal = _em * 2.25f;
        // Only as many as fit along the bottom edge.
        int room = Math.Max(1, (int)((_w * 0.92f) / (medal + _em * 0.12f)));
        foreach (BadgeInfo badge in badges.Take(room)) _badges.AddChild(_k.Medal(badge, medal));
        int n = Math.Min(room, badges.Count);
        float width = n * medal + Math.Max(0, n - 1) * _em * 0.12f;
        _badges.Position = _k.V((_w - width) / 2, _h - _em * 1.25f);
        _badges.Size = _k.V(width, medal);
    }

    private void FitBanner()
    {
        _banner.AddThemeFontSizeOverride("font_size", _k.F(_em * 1.55f));
        Kit.FitScaled(_banner, _k.U(_w * 0.86f), _k.F(_em * 0.9f));
        _banner.CustomMinimumSize = new Vector2(_k.U(_bannerWidth), 0);
    }

    /// <summary>The card's drop shadow, plus a gold glow for the leader.</summary>
    private Control Shadow(bool glow)
    {
        Control holder = _k.Box(_w, _h);
        Panel Add(Color color, float size, float offsetY)
        {
            var panel = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
            StyleBoxFlat box = RecapTheme.Box(RecapTheme.Clear, _k.U(_em * 1.2f));
            box.ShadowColor = color;
            box.ShadowSize = _k.F(size);
            box.ShadowOffset = new Vector2(0, _k.U(offsetY));
            panel.AddThemeStyleboxOverride("panel", box);
            _k.At(panel, _w * 0.05f, _h * 0.03f, _w * 0.9f, _h * 0.94f);
            holder.AddChild(panel);
            return panel;
        }
        if (glow) _glowPanel = Add(new Color(RecapTheme.Gold, 0.45f), _em * 2.2f, 0);
        Add(new Color(0, 0, 0, 0.55f), _em * 1.4f, _em * 0.9f);
        return holder;
    }

    private static Shader? _foilShader;

    /// <summary>A gold sheen that sweeps along the card's neon lines every few seconds, like a rare foil card.</summary>
    private Control Foil((Vector2[] Points, bool Closed)[] lines, float width, float still)
    {
        _foilShader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                render_mode blend_add;
                uniform vec2 size = vec2(1.0);
                uniform float offset = 0.0;
                uniform float still = -1.0;
                varying vec2 local;
                void vertex() { local = VERTEX / size; }
                void fragment() {
                    float a = texture(TEXTURE, UV).a;
                    float d = local.x * 0.8 + local.y * 0.45;
                    float sweep = (still >= 0.0 ? still : fract(TIME * 0.18 + offset)) * 2.6 - 0.7;
                    float band = smoothstep(0.13, 0.0, abs(d - sweep)) * 0.85 + smoothstep(0.08, 0.0, abs(d - sweep - 0.3)) * 0.55;
                    COLOR = vec4(1.0, 0.9, 0.6, band * a * 0.8);
                }
                """,
        };
        var material = new ShaderMaterial { Shader = _foilShader };
        material.SetShaderParameter("size", _k.V(_w, _h));
        material.SetShaderParameter("still", still);
        Control sheen = _k.Box(0, 0);
        foreach ((Vector2[] points, bool closed) in lines)
        {
            Line2D stroke = Kit.Stroke(points.Select(p => _k.V(p.X, p.Y)).ToArray(), closed, Colors.White, _k.U(width * 1.6f));
            stroke.Material = material;
            sheen.AddChild(stroke);
        }
        return sheen;
    }
}
