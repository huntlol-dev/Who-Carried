using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using WhoCarried.Core;

namespace WhoCarried.Game;

/// <summary>
/// The potion being used right now, in or out of combat, for as long as its effect runs: a potion thrown at a teammate
/// names its owner as the giver of what it does. Any potion, a mod's included.
/// </summary>
internal static class PotionUse
{
    private static readonly EffectScopes Scopes = new();

    private static PotionModel? Current => Scopes.Effect as PotionModel;

    public static ulong? Owner
    {
        get { try { return Current?.Owner?.NetId; } catch (Exception) { return null; } }
    }

    public static string? Id => Current?.Id.Entry;

    public static EffectScopes.Frame Enter(PotionModel potion) => Scopes.EnterEffect(potion);

    public static void Leave(EffectScopes.Frame? frame, Task? returned) => Scopes.LeaveEffect(frame, returned);

    /// <summary>A run or fight starting: a potion use that never finished (a run left mid-choice) stops counting.</summary>
    public static void NewFight() => Scopes.NewFight();
}

[HarmonyPatch(typeof(PotionModel), nameof(PotionModel.OnUseWrapper))]
internal static class PotionUsePatch
{
    private static void Prefix(PotionModel __instance, out EffectScopes.Frame? __state) => __state = PotionUse.Enter(__instance);

    private static void Finalizer(EffectScopes.Frame? __state, Task? __result) => PotionUse.Leave(__state, __result);
}
