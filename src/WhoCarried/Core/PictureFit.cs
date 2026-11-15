namespace WhoCarried.Core;

/// <summary>
/// Fitting a picture into a box, from CSS's object-fit: cover (zoom 1: fills the box, cropping) to contain (zoom 0:
/// the whole picture, leaving strips). What's left of the box around <see cref="Placement.Dest"/> is the strips.
/// </summary>
public static class PictureFit
{
    public readonly record struct Rect(float X, float Y, float W, float H);

    /// <param name="Dest">Where the picture is drawn, in the box's own coordinates.</param>
    /// <param name="Source">The part of the picture drawn there, in the picture's pixels.</param>
    public readonly record struct Placement(Rect Dest, Rect Source);

    /// <param name="zoom">1 = cover, 0 = contain, in between scales between the two. Clamped to 0–1.</param>
    /// <param name="focusY">Which band is kept when the picture is cropped top and bottom: 0 the top, 1 the bottom.</param>
    /// <returns>Null when the box or the picture has no size.</returns>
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

    /// <summary>
    /// Fills the strips beside a zoomed-out picture by stretching its outer parts sideways: the middle stays exactly
    /// where <paramref name="place"/> put it, and the stretch grows evenly from none to its most at the box's edge, so
    /// there is no seam. Returns the pieces to draw left to right; just <paramref name="place"/> when there are no strips.
    /// </summary>
    /// <param name="reach">How much of the picture each side takes part, in strip widths: more is a gentler stretch.</param>
    public static IReadOnlyList<Placement> Spread(Placement place, float boxW, int slices = 12, float reach = 4)
    {
        Rect dest = place.Dest, source = place.Source;
        float strip = (boxW - dest.W) / 2;
        if (strip <= 0.5f || dest.W <= 0 || source.W <= 0 || slices < 1) return new[] { place };
        float scale = dest.W / source.W;
        // The part of the picture stretched on each side, as drawn before stretching; never past the middle.
        float zone = Math.Min(strip * Math.Max(1, reach), dest.W / 2);
        // Slices of equal picture width, drawn at widths falling evenly from `most` at the edge to 1 by the middle.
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
        // The right side mirrors the left.
        for (int i = slices - 1; i >= 0; i--)
        {
            Placement p = left[i];
            float sourceX = source.X + source.W - (p.Source.X - source.X) - p.Source.W;
            pieces.Add(new Placement(new Rect(boxW - p.Dest.X - p.Dest.W, dest.Y, p.Dest.W, dest.H), new Rect(sourceX, source.Y, p.Source.W, source.H)));
        }
        return pieces;
    }
}
