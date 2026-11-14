using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WhoCarried.Game;

namespace WhoCarried.UI;

/// <summary>
/// The game's controller button icons on the recap (LB and RB by the tabs, B on Close, Y on Export as image), shown
/// only in controller mode, in the controller's own style, and following rebinding. A missing glyph is left out.
/// </summary>
internal sealed class PadHints
{
    private readonly List<(TextureRect Rect, StringName Action)> _glyphs = new();
    private readonly List<(Button Button, StringName Action, Texture2D? MouseIcon)> _buttons = new();
    private readonly Dictionary<Button, int> _iconCaps = new();
    private readonly List<Control> _mouseOnly = new();

    public void Glyph(TextureRect rect, StringName action) => _glyphs.Add((rect, action));

    /// <summary>Hidden in controller mode: the keyboard half of a hint whose other half is a glyph.</summary>
    public void MouseOnly(Control control) => _mouseOnly.Add(control);

    /// <summary>In controller mode the button's icon becomes the glyph; in mouse mode it's its own again.</summary>
    public void OnButton(Button button, StringName action)
    {
        _buttons.Add((button, action, button.Icon));
        // The fonts only measure once the stone is in the tree, so it's fitted again whenever its size need changes.
        button.MinimumSizeChanged += () => Fit(button);
    }

    /// <summary>Shows the right hints now and follows the game's input mode and rebinding until the panel closes.</summary>
    public void Attach(Control root)
    {
        Update();
        Callable update = Callable.From(Update);
        var sources = new List<(GodotObject Source, StringName Signal)>();
        if (NControllerManager.Instance is NControllerManager controllers)
        {
            sources.Add((controllers, NControllerManager.SignalName.ControllerDetected));
            sources.Add((controllers, NControllerManager.SignalName.MouseDetected));
        }
        if (NInputManager.Instance is NInputManager input) sources.Add((input, NInputManager.SignalName.InputRebound));
        foreach ((GodotObject source, StringName signal) in sources) source.Connect(signal, update);
        root.TreeExiting += () =>
        {
            foreach ((GodotObject source, StringName signal) in sources)
                if (GodotObject.IsInstanceValid(source) && source.IsConnected(signal, update)) source.Disconnect(signal, update);
        };
    }

    /// <summary>Shows the right hints on controls added after <see cref="Attach"/> (a rebuilt panel), and forgets freed ones.</summary>
    public void Refresh()
    {
        _glyphs.RemoveAll(g => !GodotObject.IsInstanceValid(g.Rect));
        _buttons.RemoveAll(b => !GodotObject.IsInstanceValid(b.Button));
        foreach (Button gone in _iconCaps.Keys.Where(b => !GodotObject.IsInstanceValid(b)).ToList()) _iconCaps.Remove(gone);
        _mouseOnly.RemoveAll(c => !GodotObject.IsInstanceValid(c));
        Update();
    }

    private void Update()
    {
        try
        {
            bool pad = PadInput.ControllerMode;
            foreach ((TextureRect rect, StringName action) in _glyphs)
            {
                if (!GodotObject.IsInstanceValid(rect)) continue;
                rect.Texture = pad ? Icon(action) : null;
                rect.Visible = rect.Texture != null;
            }
            foreach ((Button button, StringName action, Texture2D? mouseIcon) in _buttons)
            {
                if (!GodotObject.IsInstanceValid(button)) continue;
                Texture2D? icon = (pad ? Icon(action) : null) ?? mouseIcon;
                // The slab caps a glyph's width (icon_max_width), but a large glyph (Y, View) still stood taller than
                // the words and pushed the stone's height up. The cap is narrowed until the stone keeps its own height.
                if (!_iconCaps.TryGetValue(button, out int cap)) _iconCaps[button] = cap = button.GetThemeConstant("icon_max_width");
                if (cap > 0) button.AddThemeConstantOverride("icon_max_width", cap);
                button.Icon = icon;
                Fit(button);
            }
            foreach (Control control in _mouseOnly)
                if (GodotObject.IsInstanceValid(control)) control.Visible = !pad;
        }
        catch (Exception e)
        {
            Tracker.LogError("controller hints", e);
        }
    }

    private bool _fitting;

    /// <summary>
    /// Keeps a stone at its own height with a glyph in it: a large glyph (Y, View) stood taller than the words and
    /// pushed the height up, so its width cap is narrowed until it doesn't. The width is re-fitted (a slab's width is
    /// pinned to its words, and ExpandIcon would scale a late glyph to nothing); the height goes back to the slab's
    /// own once a glyph leaves, so switching to the mouse and back never leaves a stone taller.
    /// </summary>
    private void Fit(Button button)
    {
        if (_fitting || !GodotObject.IsInstanceValid(button)) return;
        _fitting = true;
        try
        {
            if (_iconCaps.TryGetValue(button, out int cap) && cap > 0 && button.Icon != null && button.CustomMinimumSize.Y > 0)
            {
                button.AddThemeConstantOverride("icon_max_width", cap);
                for (int fit = cap; fit > 8 && button.GetCombinedMinimumSize().Y > button.CustomMinimumSize.Y + 0.5f; )
                    button.AddThemeConstantOverride("icon_max_width", --fit);
            }
            Vector2 min = button.GetCombinedMinimumSize();
            button.Size = new Vector2(min.X, Math.Max(min.Y, button.CustomMinimumSize.Y));
        }
        catch (Exception e)
        {
            Tracker.LogError("controller hints", e);
        }
        finally
        {
            _fitting = false;
        }
    }

    private static Texture2D? Icon(StringName action) => NInputManager.Instance?.GetHotkeyIcon(action);
}
