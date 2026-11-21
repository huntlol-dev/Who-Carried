namespace WhoCarried.Core;

public static class AwardGrid
{
    public const float AreaW = 1130, AreaH = 640, MaxStep = 226, GapX = 20, GapY = 22;

    public readonly record struct Layout(float Width, float Step, int Columns, float RowStep);

    public static Layout For(int count)
    {
        int rows = count <= 5 ? 1 : count <= 10 ? 2 : 3;
        int columns = Math.Max(1, (count + rows - 1) / rows);
        float tallest = (AreaH - GapY * (rows - 1)) / rows / HandLayout.Aspect + GapX;
        float step = Math.Min(Math.Min(MaxStep, AreaW / columns), tallest);
        float width = step - GapX;
        return new Layout(width, step, columns, width * HandLayout.Aspect + GapY);
    }
}
