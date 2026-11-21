namespace WhoCarried.Core;

public static class ShareLayout
{
    public const float Width = 1600;

    public const float MinHeight = 900;

    public const float Scale = 1.2f;

    public static int PixelWidth => (int)MathF.Round(Width * Scale);

    public const float BarHeight = 78, HandGap = 16;

    public const float SourcesTop = 96, NoteTop = 608;

    public const float BottomTop = 640;

    public const float Side = 40, Gap = 12;

    public static int SourceRows(int players) => players switch
    {
        <= 1 => 6,
        2 => 4,
        <= 4 => 2,
        _ => 1,
    };

    public const int SupportRow = 5;

    public static int SupportColumns(int kinds) => kinds > SupportRow ? (kinds + 1) / 2 : Math.Max(3, kinds);

    public static int CompactSupportColumns(int kinds) => kinds > SupportRow ? (kinds + 1) / 2 : Math.Max(1, kinds);
}
