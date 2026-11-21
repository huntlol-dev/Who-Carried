using Godot;
using MegaCrit.Sts2.Core.Platform;
using Steamworks;
using WhoCarried.Game;

namespace WhoCarried.UI;

internal static class SteamScreenshot
{
    private const double AnswerTimeout = 15;

    private static Callback<ScreenshotReady_t>? _ready;
    private static readonly Dictionary<ScreenshotHandle, Action<string?>> Waiting = new();

    public static bool Available => PlatformUtil.PrimaryPlatform == PlatformType.Steam;

    public static void Write(Image image, string caption, Action<string?> onDone)
    {
        try
        {
            Image rgb = (Image)image.Duplicate();
            if (rgb.GetFormat() != Image.Format.Rgb8) rgb.Convert(Image.Format.Rgb8);
            byte[] data = rgb.GetData();
            Track(SteamScreenshots.WriteScreenshot(data, (uint)data.Length, rgb.GetWidth(), rgb.GetHeight()), caption, onDone);
        }
        catch (Exception e)
        {
            Tracker.LogError("steam screenshot", e);
            onDone(e.Message);
        }
    }

    private static void Track(ScreenshotHandle handle, string caption, Action<string?> onDone)
    {
        if (handle == ScreenshotHandle.Invalid)
        {
            onDone("Steam didn't take the image");
            return;
        }
        _ready ??= Callback<ScreenshotReady_t>.Create(OnReady);
        SteamScreenshots.SetLocation(handle, caption);
        Waiting[handle] = onDone;
        Later.Run(AnswerTimeout, () =>
        {
            if (Waiting.Remove(handle, out Action<string?>? late)) late("no answer from Steam");
        });
    }

    private static void OnReady(ScreenshotReady_t ready)
    {
        if (!Waiting.Remove(ready.m_hLocal, out Action<string?>? done)) return;
        done(ready.m_eResult == EResult.k_EResultOK ? null : ready.m_eResult.ToString());
    }
}
