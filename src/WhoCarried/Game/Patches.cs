using System.Reflection;
using MegaCrit.Sts2.Core.Commands;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.ValueProps;
using WhoCarried.Core;
using WhoCarried.UI;

namespace WhoCarried.Game;

// Parameter names must match the game's method parameters exactly (Harmony binds by name).

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDamageGiven))]
internal static class AfterDamageGivenPatch
{
    private static void Prefix(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult results,
                               Creature target, CardModel? cardSource, out bool __state)
    {
        __state = true;
        Observe(choiceContext, dealer, results, target, cardSource);
    }

    /// <summary>Harmony skips our Prefix when another mod's returns false, but it still runs a Postfix.</summary>
    private static void Postfix(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult results,
                                Creature target, CardModel? cardSource, bool __state)
    {
        if (!__state) Observe(choiceContext, dealer, results, target, cardSource);
    }

    private static void Observe(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult results,
                                Creature target, CardModel? cardSource)
    {
        try { Tracker.OnDamage(choiceContext, dealer, results, target, cardSource); }
        catch (Exception e) { Tracker.LogError("AfterDamageGiven", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeDamageReceived))]
internal static class BeforeDamageReceivedPatch
{
    private static void Prefix(Creature target, decimal amount, ValueProp props, Creature? dealer,
                               CardModel? cardSource, out bool __state)
    {
        __state = true;
        Observe(target, amount, props, dealer, cardSource);
    }

    /// <summary>Harmony skips our Prefix when another mod's returns false, but it still runs a Postfix.</summary>
    private static void Postfix(Creature target, decimal amount, ValueProp props, Creature? dealer,
                                CardModel? cardSource, bool __state)
    {
        if (!__state) Observe(target, amount, props, dealer, cardSource);
    }

    private static void Observe(Creature target, decimal amount, ValueProp props, Creature? dealer,
                                CardModel? cardSource)
    {
        try { Tracker.OnBeforeDamage(target, amount, props, dealer, cardSource); }
        catch (Exception e) { Tracker.LogError("BeforeDamageReceived", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
internal static class ModifyDamagePatch
{
    private static void Postfix(Creature? target, Creature? dealer, decimal damage, ValueProp props,
                                ModifyDamageHookType modifyDamageHookType, CardPreviewMode previewMode, decimal __result)
    {
        if (target == null || modifyDamageHookType != ModifyDamageHookType.All || previewMode != CardPreviewMode.None) return;
        try { DebuffBonusTracker.OnDamageCalculated(target, dealer, damage, props, __result); }
        catch (Exception e) { Tracker.LogError("ModifyDamage", e); }
    }
}

/// <summary>
/// The game's HP-loss calculation: the one place every layer between block and HP settles, whoever added it. What a
/// layer ate is the difference between what went in and what came out (see <see cref="AbsorbLayers"/>).
/// Runs last of all the patches on this method, so it sees what other mods' layers left behind.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyHpLost))]
internal static class ModifyHpLostPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(Creature target, decimal amount, HpLossHookPhase phases, decimal __result,
                                ref IEnumerable<AbstractModel> modifiers)
    {
        // Real damage settles one phase at a time; a call naming several is a preview and never removes HP. Checked by
        // shape, not by name: the phase numbers differ between game versions (see HpLossPhases).
        if (!HpLossPhases.IsSingle((int)phases)) return;
        try { AbsorbLayers.Measured(target, amount, __result, modifiers); }
        catch (Exception e) { Tracker.LogError("ModifyHpLost", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeBlockGained))]
internal static class BeforeBlockGainedPatch
{
    private static void Prefix(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        try { Tracker.OnBeforeBlock(creature, amount, props, cardSource); }
        catch (Exception e) { Tracker.LogError("BeforeBlockGained", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterBlockGained))]
internal static class AfterBlockGainedPatch
{
    private static void Prefix(Creature creature, decimal amount, CardModel? cardSource)
    {
        try { Tracker.OnBlockGained(creature, amount, cardSource); }
        catch (Exception e) { Tracker.LogError("AfterBlockGained", e); }
    }
}

[HarmonyPatch(typeof(PlayerCombatState), nameof(PlayerCombatState.GainEnergy))]
internal static class GainEnergyPatch
{
    private static void Prefix(decimal amount, Player ____player)
    {
        try { Tracker.OnEnergyGained(____player, amount); }
        catch (Exception e) { Tracker.LogError("PlayerCombatState.GainEnergy", e); }
    }
}

[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Heal))]
internal static class HealPatch
{
    private static void Prefix(Creature creature, decimal amount)
    {
        try { Tracker.OnHealed(creature, amount); }
        catch (Exception e) { Tracker.LogError("Heal", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardDrawn))]
internal static class AfterCardDrawnPatch
{
    private static void Prefix(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        try { Tracker.OnCardDrawn(choiceContext, card, fromHandDraw); }
        catch (Exception e) { Tracker.LogError("AfterCardDrawn", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardGeneratedForCombat))]
internal static class CardGeneratedPatch
{
    private static void Prefix(CardModel card, Player? creator)
    {
        try { Tracker.OnCardCreated(card, creator); }
        catch (Exception e) { Tracker.LogError("AfterCardGeneratedForCombat", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterPowerAmountChanged))]
internal static class AfterPowerAmountChangedPatch
{
    private static void Prefix(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier,
                               CardModel? cardSource)
    {
        try { Tracker.OnPowerChanged(choiceContext, power, amount, applier, cardSource); }
        catch (Exception e) { Tracker.LogError("AfterPowerAmountChanged", e); }
    }
}

[HarmonyPatch(typeof(DoomPower), nameof(DoomPower.DoomKill))]
internal static class DoomKillPatch
{
    private static void Prefix(IReadOnlyList<Creature> creatures)
    {
        try { Tracker.OnDoomKill(creatures); }
        catch (Exception e) { Tracker.LogError("DoomKill", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
internal static class AfterDeathPatch
{
    private static void Prefix(Creature creature, bool wasRemovalPrevented)
    {
        try
        {
            if (!wasRemovalPrevented && creature.IsPlayer && creature.Player is Player player) Tracker.OnPlayerDied(player);
        }
        catch (Exception e) { Tracker.LogError("AfterDeath", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnStart))]
internal static class BeforeSideTurnStartPatch
{
    private static void Prefix()
    {
        try { Tracker.OnSideTurnStart(); }
        catch (Exception e) { Tracker.LogError("BeforeSideTurnStart", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCombatStart))]
internal static class BeforeCombatStartPatch
{
    private static void Prefix(IRunState runState, ICombatState? combatState)
    {
        try { Tracker.OnCombatStart(runState, combatState); }
        catch (Exception e) { Tracker.LogError("BeforeCombatStart", e); }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
internal static class AfterCombatEndPatch
{
    private static void Prefix(IRunState runState)
    {
        try { Tracker.OnCombatEnd(runState); }
        catch (Exception e) { Tracker.LogError("AfterCombatEnd", e); }
    }
}

/// <summary>
/// The run is over. OnEnded returns the saved run up to v0.111 and a result wrapping it from v0.113; Harmony refuses a
/// __result typed as either on the other game, so take it as object (see <see cref="GameCompat.RunFrom"/>).
/// </summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.OnEnded))]
internal static class RunEndedPatch
{
    private static void Postfix(bool isVictory, object? __result)
    {
        try { Tracker.OnRunEnded(isVictory, GameCompat.RunFrom(__result)); }
        catch (Exception e) { Tracker.LogError("RunManager.OnEnded", e); }
    }
}

[HarmonyPatch]
internal static class NewRunSetUpPatch
{
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer)),
        AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer)),
    ];

    private static void Prefix()
    {
        try { Tracker.OnRunSetUp(saved: false); }
        catch (Exception e) { Tracker.LogError("new run set-up", e); }
    }
}

/// <summary>
/// The game setting up a run loaded from a save: Continue, or joining a co-op run the host reloaded. A co-op guest
/// takes this path too, even when its reload count is still 0 (v0.107 bumped it only for the host).
/// </summary>
[HarmonyPatch]
internal static class SavedRunSetUpPatch
{
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer)),
        AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpSavedMultiplayer)),
    ];

    private static void Prefix()
    {
        try { Tracker.OnRunSetUp(saved: true); }
        catch (Exception e) { Tracker.LogError("saved run set-up", e); }
    }
}

[HarmonyPatch(typeof(NGameOverScreen), nameof(NGameOverScreen._Ready))]
internal static class GameOverScreenPatch
{
    private static void Postfix(NGameOverScreen __instance)
    {
        try { RecapUi.OnGameOverScreen(__instance); }
        catch (Exception e) { Tracker.LogError("NGameOverScreen._Ready", e); }
    }
}

[HarmonyPatch(typeof(NTopBar), nameof(NTopBar.Initialize))]
internal static class TopBarPatch
{
    private static void Postfix(NTopBar __instance)
    {
        try { TopBarButton.AddTo(__instance); }
        catch (Exception e) { Tracker.LogError("NTopBar.Initialize", e); }
    }
}

[HarmonyPatch(typeof(NTopBar), "UpdateNavigation")]
internal static class TopBarNavigationPatch
{
    private static void Postfix(NTopBar __instance)
    {
        try { TopBarButton.JoinNavigation(__instance); }
        catch (Exception e) { Tracker.LogError("NTopBar.UpdateNavigation", e); }
    }
}

/// <summary>Block removed without a hit: v0.111 and later pass context and remover; v0.107 passed only two arguments.</summary>
[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.LoseBlock))]
internal static class LoseBlockPatch
{
    private static void Prefix(object?[] __args)
    {
        try
        {
            if (__args.Length == 4 && __args[1] is Creature target && __args[2] is decimal amount)
                Tracker.OnBlockStripped(__args[0] as PlayerChoiceContext, target, amount, __args[3] as Creature);
            else if (__args.Length == 2 && __args[0] is Creature creature && __args[1] is decimal legacyAmount)
                Tracker.OnLegacyBlockStripped(creature, legacyAmount);
        }
        catch (Exception e) { Tracker.LogError("LoseBlock", e); }
    }
}

[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.SetCurrentHp))]
internal static class SetCurrentHpPatch
{
    private static void Prefix(Creature creature, decimal amount)
    {
        try { Tracker.OnHpSet(creature, amount); }
        catch (Exception e) { Tracker.LogError("SetCurrentHp", e); }
    }
}
