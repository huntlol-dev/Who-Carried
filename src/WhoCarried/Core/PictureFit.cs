namespace WhoCarried.Core;

public static class PictureFit
{
    public readonly record struct Rect(float X, float Y, float W, float H);

    public readonly record struct Placement(Rect Dest, Rect Source);

    public static Placement? Place(float boxW, float boxH, float picW, float picH, float zoom = 1, float focusY = 0.5f)
    {
        if (boxW <= 0 || boxH <= 0 || picW <= 0 || picH <= 0) return null;
        zoom = Math.Clamp(zoom, 0, 1);
        float cover = Math.Max(boxW / picW, boxH / picH), contain = Math.Min(boxW / picW, boxH / picH);
        float scale = contain + (cover - contain) * zoom;
        float w = Math.Min(boxW, picW * scale), h = Math.Min(boxH, picH * scale);
        var dest = new Rect((boxW - w) / 2, (boxH - h) / 2, w, h);
        float srcW = w / scale, srcH = h / scale;
        var source = new Rect((picW - srcW) / 2, (picH - srcH) * focusY, srcW, srcH);
        return new Placement(dest, source);
    }

    public static IReadOnlyList<Placement> Spread(Placement place, float boxW, int slices = 12, float reach = 4)
    {
        Rect dest = place.Dest, source = place.Source;
        float strip = (boxW - dest.W) / 2;
        if (strip <= 0.5f || dest.W <= 0 || source.W <= 0 || slices < 1) return new[] { place };
        float scale = dest.W / source.W;
        float zone = Math.Min(strip * Math.Max(1, reach), dest.W / 2);
        float most = 1 + 2 * strip / zone, slice = zone / slices;
        var pieces = new List<Placement>(slices * 2 + 1);
        var left = new List<Placement>(slices);
        float x = 0;
        for (int i = 0; i < slices; i++)
        {
            float width = slice * (1 + (most - 1) * (1 - (i + 0.5f) / slices));
            left.Add(new Placement(new Rect(x, dest.Y, width, dest.H), new Rect(source.X + i * slice / scale, source.Y, slice / scale, source.H)));
            x += width;
        }
        pieces.AddRange(left);
        float middle = dest.W - 2 * zone;
        if (middle > 0.01f)
            pieces.Add(new Placement(new Rect(x, dest.Y, middle, dest.H), new Rect(source.X + zone / scale, source.Y, middle / scale, source.H)));
        for (int i = slices - 1; i >= 0; i--)
        {
            Placement p = left[i];
            float sourceX = source.X + source.W - (p.Source.X - source.X) - p.Source.W;
            pieces.Add(new Placement(new Rect(boxW - p.Dest.X - p.Dest.W, dest.Y, p.Dest.W, dest.H), new Rect(sourceX, source.Y, p.Source.W, source.H)));
        }
        return pieces;
    }
}
