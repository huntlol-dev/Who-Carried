using Godot;
using WhoCarried.Core;

namespace WhoCarried.UI;

internal sealed class PadRow(Func<int> count, Func<int> start, Action<int> show, Action clear)
{
    public PadRowShape Shape => new(count(), start());
    public void Show(int item) => show(item);
    public void Clear() => clear();
}

internal sealed class PadTab
{
    public const float ScrollStep = 90;

    public List<PadRow> Rows { get; } = new();

    public Action<int>? Scroll { get; set; }

    public IReadOnlyList<PadRowShape> Shapes() => Rows.Select(r => r.Shape).ToList();

    public static Action<int> Scrolls(ScrollContainer scroll, float stepPx) => direction =>
    {
        if (GodotObject.IsInstanceValid(scroll)) scroll.ScrollVertical += (int)(direction * stepPx);
    };
}
