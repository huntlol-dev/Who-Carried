using Godot;
using WhoCarried.Game;

namespace WhoCarried.UI;

internal static class Later
{
    public static void Run(double seconds, Action action)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        tree.CreateTimer(seconds, processAlways: true, processInPhysics: false, ignoreTimeScale: true).Timeout += () =>
        {
            try { action(); }
            catch (Exception e) { Tracker.LogError("Later", e); }
        };
    }
}
