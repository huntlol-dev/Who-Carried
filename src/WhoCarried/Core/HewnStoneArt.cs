namespace WhoCarried.Core;

public static class HewnStoneArt
{
    public readonly record struct Rgba(byte R, byte G, byte B, byte A)
    {
        public static readonly Rgba Clear = new(0, 0, 0, 0);
    }

    public readonly record struct Palette(Rgba Rim, Rgba RimLit, Rgba RimShade, Rgba Face, Rgba FaceLit, Rgba FaceShade)
    {
        public static readonly Palette Default = new(
            Rim: new Rgba(0xD6, 0x96, 0x43, 0xFF),
            RimLit: new Rgba(0xFF, 0xE2, 0x99, 0xFF),
            RimShade: new Rgba(0x78, 0x40, 0x22, 0xFF),
            Face: new Rgba(0x24, 0x50, 0x5A, 0xFF),
            FaceLit: new Rgba(0x51, 0x86, 0x8A, 0xFF),
            FaceShade: new Rgba(0x10, 0x21, 0x2E, 0xFF));

        public static readonly Palette Plain = new(
            Rim: new Rgba(0x78, 0x8A, 0x98, 0xFF),
            RimLit: new Rgba(0xC5, 0xD6, 0xCF, 0xFF),
            RimShade: new Rgba(0x37, 0x41, 0x53, 0xFF),
            Face: Default.Face,
            FaceLit: Default.FaceLit,
            FaceShade: Default.FaceShade);
    }

    public readonly record struct Result(byte[] Pixels, int Width, int Height, int Margin);

    public const int Chamfer = 6;

    public const int Rim = 2;

    public const int Margin = Chamfer + Rim + 2;

    public const int Side = 2 * Margin + 22;

    public static Result? Draw(Palette palette) => Draw(palette, Side);

    public static Result? Draw(Palette palette, int side)
    {
        if (side < 2 * Margin + 1) return null;
        var pixels = new byte[side * side * 4];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                Rgba colour = ColourAt(x, y, side, palette);
                int i = (y * side + x) * 4;
                pixels[i] = colour.R;
                pixels[i + 1] = colour.G;
                pixels[i + 2] = colour.B;
                pixels[i + 3] = colour.A;
            }
        return new Result(pixels, side, side, Margin);
    }

    private static Rgba ColourAt(int x, int y, int side, Palette p)
    {
        int left = x, right = side - 1 - x, top = y, bottom = side - 1 - y;
        int edge = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
        int corner = Math.Min(Math.Min(left + top, right + top), Math.Min(left + bottom, right + bottom)) - Chamfer;
        int depth = Math.Min(edge, corner);
        bool lit = top < bottom;

        if (depth < 0) return Rgba.Clear;
        if (depth == 0) return Mix(p.RimLit, p.RimShade, (double)y / (side - 1));
        if (depth < Rim) return p.Rim;
        if (depth == Rim) return Mix(p.FaceLit, p.FaceShade, (double)(y - Rim) / (side - 1 - 2 * Rim));
        if (corner is 4 or 5 && edge >= 4) return p.Rim;
        if (bottom == Rim + 1) return p.FaceShade;
        double slope = Math.Abs(y - side / 2) / (side / 2.0);
        return Mix(p.Face, lit ? p.FaceLit : p.FaceShade, slope * 0.72);
    }

    private static Rgba Mix(Rgba a, Rgba b, double weight)
    {
        byte Blend(byte x, byte y) => (byte)Math.Round(x + (y - x) * weight);
        return new(Blend(a.R, b.R), Blend(a.G, b.G), Blend(a.B, b.B), a.A);
    }
}
