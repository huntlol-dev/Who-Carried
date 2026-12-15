using System.Runtime.CompilerServices;
using Godot;
using WhoCarried.Core;
using WhoCarried.Game;

namespace WhoCarried.UI;

internal sealed class Live
{
    private readonly List<Action<RecapView>> _updaters = new();

    public void On(Action<RecapView> update) => _updaters.Add(update);

    public void Apply(RecapView view)
    {
        foreach (Action<RecapView> update in _updaters)
        {
            try { update(view); }
            catch (Exception e) { Tracker.LogError("live update", e); }
        }
    }
}

internal static class Anim
{
    public const double Time = 0.28;
    private static readonly ConditionalWeakTable<Node, Dictionary<string, Tween>> Running = new();

    public static void To(Node node, string property, Variant value)
    {
        if (!node.IsInsideTree())
        {
            node.Set(property, value);
            return;
        }
        var active = Running.GetOrCreateValue(node);
        if (active.TryGetValue(property, out Tween? old) && GodotObject.IsInstanceValid(old)) old.Kill();
        Tween tween = node.CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(node, property, value, Time);
        tween.Finished += () => active.Remove(property);
        active[property] = tween;
    }

    public static Tween Progress(Node node, Action<float> step)
    {
        Tween tween = node.CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenMethod(Callable.From(step), 0f, 1f, Time);
        return tween;
    }
}

internal sealed class LiveNumber
{
    private readonly Label _label;
    private readonly Func<int, string> _format;
    private readonly Control? _holder;
    private int _value, _displayed;
    private Tween? _tween;

    public LiveNumber(Label label, int value, bool tight = false, float maxWidth = 0, int minSize = 0, Func<int, string>? format = null)
    {
        _label = label;
        _format = format ?? (v => Kit.Num(v));
        _displayed = _value = value;
        MaxWidth = maxWidth;
        MinSize = minSize;
        label.Text = _format(value);
        _fullSize = label.GetThemeFontSize("font_size");
        if (maxWidth > 0) Kit.FitScaled(label, maxWidth, minSize);
        if (tight) _holder = Kit.Tight(label);
    }

    private readonly int _fullSize;

    public Control Control => _holder ?? _label;

    public Label Label => _label;

    public float MaxWidth { get; set; }

    public int MinSize { get; set; }

    public void Set(int value)
    {
        if (value == _value) return;
        int from = _displayed;
        _value = value;
        _label.Text = _format(value);
        if (MaxWidth > 0)
        {
            _label.AddThemeFontSizeOverride("font_size", _fullSize);
            Kit.FitScaled(_label, MaxWidth, MinSize);
        }
        if (_holder != null) Kit.Retight(_label, _holder);
        if (!_label.IsInsideTree()) { _displayed = value; return; }
        _tween?.Kill();
        _label.Text = _format(from);
        _tween = _label.CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        _tween.TweenMethod(Callable.From<int>(v =>
        {
            if (v == _displayed) return;
            _displayed = v;
            _label.Text = _format(v);
        }), from, value, Anim.Time);
    }
}

internal sealed class LiveBar
{
    private readonly ColorRect _fill;
    private readonly float _width;
    private readonly float _height;
    private double _fraction;

    public LiveBar(double fraction, Color color, float width, float height)
    {
        _width = width;
        _height = height;
        _fraction = Math.Clamp(fraction, 0, 1);
        var track = new ColorRect { Color = RecapTheme.Track, CustomMinimumSize = new Vector2(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fill = new ColorRect { Color = color, Size = new Vector2(FillWidth(_fraction), height), MouseFilter = Control.MouseFilterEnum.Ignore };
        track.AddChild(_fill);
        Control = Kit.Center(track);
    }

    public Control Control { get; }

    public void Set(double fraction)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        if (Math.Abs(fraction - _fraction) < 0.0005) return;
        _fraction = fraction;
        Anim.To(_fill, "size", new Vector2(FillWidth(fraction), _height));
    }

    private float FillWidth(double fraction) => fraction <= 0 ? 0 : Math.Min(_width, Math.Max(2, (float)(_width * fraction)));
}

internal sealed class KeyedRows<T>
{
    private readonly Container _box;
    private readonly Func<T, string> _key;
    private readonly Func<T, (Control Row, Action<T> Update)> _make;
    private readonly int _offset;
    private readonly Dictionary<string, (Control Row, Action<T> Update)> _rows = new();

    public KeyedRows(Container box, Func<T, string> key, Func<T, (Control Row, Action<T> Update)> make, int offset = 0)
    {
        _box = box;
        _key = key;
        _make = make;
        _offset = offset;
    }

    public int Count => _rows.Count;

    public void Sync(IEnumerable<T> items)
    {
        var seen = new HashSet<string>();
        int index = 0;
        foreach (T item in items)
        {
            string key = _key(item);
            if (!seen.Add(key)) continue;
            if (_rows.TryGetValue(key, out (Control Row, Action<T> Update) row))
            {
                row.Update(item);
            }
            else
            {
                row = _make(item);
                _rows[key] = row;
                _box.AddChild(row.Row);
            }
            int target = Math.Min(_offset + index, _box.GetChildCount() - 1);
            if (row.Row.GetIndex() != target) _box.MoveChild(row.Row, target);
            index++;
        }
        foreach (string gone in _rows.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            Control row = _rows[gone].Row;
            _box.RemoveChild(row);
            row.QueueFree();
            _rows.Remove(gone);
        }
    }
}
