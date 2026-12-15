namespace WhoCarried.Core;

public static class HandLayout
{
    public readonly record struct Slot(float X, float Y, float Tilt, float Scale);

    public const float Aspect = 1.41f;

    public const float PivotDown = 1.2f;

    public const float EmsAcross = 18.25f;

    public const float GemLeft = -1.4f, GemTop = -1.75f, GemSize = 4.6f;

    public const float HoverRise = 8f, HoverGrow = 1.03f;

    public const float TabsTop = 88f, TabsBottom = 118f, TabLine = 124f, TabGap = 4f;

    public const float PreferredTop = 148f;

    public static (float Width, Slot[] Slots) Layout(int n, float handWidth, float top)
    {
        n = Math.Max(1, n);
        float w = n == 1 ? 330 : n == 2 ? 312 : 292;
        float step = n == 1 ? 0 : n == 2 ? 400 : n <= 4 ? 256 : (handWidth - 120 - w) / (n - 1);
        float spread = (n - 1) * step + w;
        float left = n == 1 ? 190 : (handWidth - spread) / 2;
        float[] tilt = n switch
        {
            1 => new[] { 0f },
            2 => new[] { -3.5f, 3.5f },
            3 => new[] { -4f, 0f, 4f },
            4 => new[] { -5f, -1.7f, 1.7f, 5f },
            _ => Enumerable.Range(0, n).Select(i => -6f + 12f * i / (n - 1)).ToArray(),
        };
        var slots = new Slot[n];
        for (int i = 0; i < n; i++)
        {
            float drop = n >= 3 ? (Math.Abs(tilt[i]) > 3 ? 30 : 4) : 10;
            float y = top + (n == 2 ? 24 : 0) + drop - (i == 0 && n > 2 ? 16 : 0);
            slots[i] = new Slot(left + i * step, y, tilt[i], i == 0 && n > 1 ? 1.06f : 1f);
        }
        return (w, slots);
    }

    public static (float X, float Y) Point(float width, Slot slot, float x, float y)
    {
        float pivotX = width / 2, pivotY = width * Aspect * PivotDown;
        (float sin, float cos) = SinCos(slot.Tilt);
        float dx = x - pivotX, dy = y - pivotY;
        return (slot.X + pivotX + slot.Scale * (dx * cos - dy * sin), slot.Y + pivotY + slot.Scale * (dx * sin + dy * cos));
    }

    public static Slot Hovered(float width, Slot slot)
    {
        (float dx, float dy) = HoverShift(width, slot.Tilt, slot.Scale);
        return slot with { X = slot.X + dx, Y = slot.Y + dy, Scale = slot.Scale * HoverGrow };
    }

    public static (float X, float Y) HoverShift(float width, float tilt, float scale)
    {
        float middleBelowPivot = width * Aspect * (0.5f - PivotDown);
        (float sin, float cos) = SinCos(tilt);
        float grow = (1 - HoverGrow) * scale;
        return (grow * -middleBelowPivot * sin, grow * middleBelowPivot * cos - HoverRise);
    }

    public static void InsetLeader(float width, Slot[] slots, float margin)
    {
        if (slots.Length < 2) return;
        float em = width / EmsAcross;
        float left = Point(width, Hovered(width, slots[0]), GemLeft * em, GemTop * em).X;
        if (left >= margin) return;
        for (int i = 0; i < slots.Length - 1; i++)
        {
            float shift = (margin - left) * (slots.Length - 1 - i) / (slots.Length - 1);
            slots[i] = slots[i] with { X = slots[i].X + shift };
        }
    }

    public static float Reach(float width, Slot slot, bool hovered)
    {
        if (hovered) slot = Hovered(width, slot);
        float em = width / EmsAcross;
        (float X, float Y)[] corners =
        {
            (0, 0), (width, 0), (GemLeft * em, GemTop * em), ((GemLeft + GemSize) * em, GemTop * em),
        };
        return corners.Min(c => Point(width, slot, c.X, c.Y).Y);
    }

    public static float TopClearOfTabs(int n, float handWidth)
    {
        (float w, Slot[] slots) = Layout(n, handWidth, PreferredTop);
        float highest = slots.Min(s => Reach(w, s, hovered: true));
        return PreferredTop + Math.Max(0f, TabsBottom + TabGap - highest);
    }

    public static float TopBelow(float line, int n, float handWidth)
    {
        (float w, Slot[] slots) = Layout(n, handWidth, PreferredTop);
        float highest = slots.Min(s => Reach(w, s, hovered: false));
        return PreferredTop + (line - highest);
    }

    private static (float Sin, float Cos) SinCos(float degrees)
    {
        double radians = degrees * Math.PI / 180;
        return ((float)Math.Sin(radians), (float)Math.Cos(radians));
    }
}
