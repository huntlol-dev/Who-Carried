using Godot;

namespace WhoCarried.UI;

internal enum SortMark { Both, Down, Up }

/// <summary>A sorting heading's mark: one of three arrows, in one colour.</summary>
internal sealed class SortMarkView
{
    public Control Root { get; }
    private readonly Polygon2D[] _shapes;

    public SortMarkView(Control root, Polygon2D[] shapes)
    {
        Root = root;
        _shapes = shapes;
    }

    public void Show(SortMark mark, Color color)
    {
        for (int i = 0; i < _shapes.Length; i++)
        {
            _shapes[i].Visible = i == (int)mark;
            _shapes[i].Color = color;
        }
    }
}

/// <summary>
/// The run history page's drawn marks: the sort arrows, a group's chevron and the crown. Shapes, not font glyphs, so
/// their size and weight are ours. Points are in mockup px on the box named beside each shape.
/// </summary>
internal static class HistoryMarks
{
    private static float D(float mock) => HistoryRows.D(mock);

    // On a 9 x 13 box.
    private static readonly float[] Both = { 4.5f, 0, 9, 4.6f, 5.7f, 4.6f, 5.7f, 8.4f, 9, 8.4f, 4.5f, 13, 0, 8.4f, 3.3f, 8.4f, 3.3f, 4.6f, 0, 4.6f };
    private static readonly float[] Down = { 3.3f, 0, 5.7f, 0, 5.7f, 7.6f, 9, 7.6f, 4.5f, 13, 0, 7.6f, 3.3f, 7.6f };
    private static readonly float[] Up = { 4.5f, 0, 9, 5.4f, 5.7f, 5.4f, 5.7f, 13, 3.3f, 13, 3.3f, 5.4f, 0, 5.4f };
    // On a 10 x 10 box: pointing down (open) and right (collapsed).
    private static readonly float[] ChevronOpen = { 1.5f, 3, 5, 7, 8.5f, 3 };
    private static readonly float[] ChevronShut = { 3, 1.5f, 7, 5, 3, 8.5f };
    // On an 18 x 13 box.
    private static readonly float[] CrownShape = { 1.2f, 3.6f, 5.2f, 6.6f, 9, 1.2f, 12.8f, 6.6f, 16.8f, 3.6f, 15.3f, 11.8f, 2.7f, 11.8f };

    public const float SortWidth = 9, SortHeight = 13, ChevronSize = 10, CrownWidth = 18, CrownHeight = 13;

    public static SortMarkView Sort(Kit k)
    {
        Control root = Holder(k, SortWidth, SortHeight);
        var shapes = new[] { Fill(k, Both, Colors.White), Fill(k, Down, Colors.White), Fill(k, Up, Colors.White) };
        foreach (Polygon2D shape in shapes) root.AddChild(shape);
        var view = new SortMarkView(root, shapes);
        view.Show(SortMark.Both, RecapTheme.Muted);
        return view;
    }

    public static Control Chevron(Kit k, bool open, Color color)
    {
        Control root = Holder(k, ChevronSize, ChevronSize);
        root.AddChild(Stroke(k, open ? ChevronOpen : ChevronShut, color, 1.8f, closed: false));
        return root;
    }

    /// <summary>Gold with a dark edge. It means one thing: this player dealt the most damage in the run.</summary>
    public static Control Crown(Kit k)
    {
        Control root = Holder(k, CrownWidth, CrownHeight);
        root.Name = "Crown";
        root.AddChild(Fill(k, CrownShape, RecapTheme.Gold));
        root.AddChild(Stroke(k, CrownShape, RecapTheme.Plaque, 1.3f, closed: true));
        return root;
    }

    private static Control Holder(Kit k, float width, float height) => new()
    {
        CustomMinimumSize = k.V(D(width), D(height)),
        Size = k.V(D(width), D(height)),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private static Vector2[] Points(Kit k, float[] xy, bool closed)
    {
        var points = new List<Vector2>();
        for (int i = 0; i < xy.Length; i += 2) points.Add(k.V(D(xy[i]), D(xy[i + 1])));
        if (closed) points.Add(points[0]);
        return points.ToArray();
    }

    private static Polygon2D Fill(Kit k, float[] xy, Color color) => new()
    {
        Polygon = Points(k, xy, closed: false),
        Color = color,
        Antialiased = true,
    };

    private static Line2D Stroke(Kit k, float[] xy, Color color, float width, bool closed) => new()
    {
        Points = Points(k, xy, closed),
        DefaultColor = color,
        Width = k.U(D(width)),
        JointMode = Line2D.LineJointMode.Round,
        BeginCapMode = Line2D.LineCapMode.Round,
        EndCapMode = Line2D.LineCapMode.Round,
        Antialiased = true,
    };
}
