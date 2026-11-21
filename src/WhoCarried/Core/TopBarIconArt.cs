namespace WhoCarried.Core;

public static class TopBarIconArt
{
    public const int Width = 72, Height = 64, Block = 4;
    public const float ArtScale = 1.625f;
    public const float RenderScale = ArtScale * Block;

    public static int RenderWidth => (int)MathF.Round(Width * RenderScale);
    public static int RenderHeight => (int)MathF.Round(Height * RenderScale);
    public static int ArtWidth => RenderWidth / Block;
    public static int ArtHeight => RenderHeight / Block;

    public const float Slot = 80f, BoxTop = 8f;

    public const float NudgeLeft = 8f;

    public const float HoverGrow = 1.1f, HoverBright = 1.1f, PressDim = 0.4f, SettleSeconds = 1f;

    public const string SvgResource = "WhoCarried.TopBarIcon.svg";
}
