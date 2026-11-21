using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using WhoCarried.Core;

namespace WhoCarried.Game;

internal static class EffectSources
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Type[] HookBases = { typeof(AbstractModel), typeof(OrbModel) };

    private static readonly EffectScopes Scopes = new();
    private static bool _tried;

    public static bool Enabled { get; private set; }

    public static AbstractModel? DamageSource => Enabled ? Scopes.DamageSource as AbstractModel : null;

    public static AbstractModel? Running => Scopes.Effect as AbstractModel;

    public static void NewFight() => Scopes.NewFight();

    public static void InstallOnce(string dataDir)
    {
        if (_tried) return;
        _tried = true;
        (Settings settings, _) = Settings.Load(dataDir);

        var clock = Stopwatch.StartNew();
        var harmony = new Harmony("whocarried.effects");
        List<MethodInfo> hooks = TurnBoundaryHooks(Models.Types(), out int generic);
        int watched = Patch(harmony, hooks, nameof(EnterEffect), nameof(LeaveEffect));
        // The overload every other one hands its creatures to: v0.113 added a card source, and the old form now just
        // passes null on, so one-creature and damage kills skip it there.
        MethodInfo? kill = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Kill),
                               new[] { typeof(IReadOnlyCollection<Creature>), typeof(CardModel), typeof(bool) })
                           ?? AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Kill),
                               new[] { typeof(IReadOnlyCollection<Creature>), typeof(bool) });
        bool kills = kill != null && Patch(harmony, new[] { kill }, nameof(EnterKill), nameof(LeaveKill)) > 0;
        string damage = "damage commands off (experimental)";
        if (settings.ExperimentalEffectSources)
        {
            List<MethodInfo> commands = typeof(CreatureCmd).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == nameof(CreatureCmd.Damage)).ToList();
            int pinned = Patch(harmony, commands, nameof(EnterDamage), nameof(LeaveDamage));
            Enabled = pinned > 0;
            damage = $"{pinned}/{commands.Count} damage commands{(Enabled ? "" : " (OFF: none patched)")}";
        }
        string leftAlone = generic > 0 ? $" ({generic} in generic classes left alone)" : "";
        Tracker.Note($"effect sources: watching {watched}/{hooks.Count} turn-boundary hooks{leftAlone}, kill command {(kills ? "on" : "OFF")}, " +
                     $"{damage}, in {clock.ElapsedMilliseconds} ms");
    }

    private static List<MethodInfo> TurnBoundaryHooks(IEnumerable<Type> types, out int generic)
    {
        var found = new HashSet<MethodInfo>();
        var shared = new HashSet<MethodInfo>();
        foreach (Type type in types)
        {
            if (type.IsAbstract || !typeof(AbstractModel).IsAssignableFrom(type)) continue;
            try
            {
                foreach (MethodInfo method in type.GetMethods(Instance))
                {
                    if (method.IsAbstract || !method.IsVirtual || method.ContainsGenericParameters) continue;
                    if (method.ReturnType != typeof(Task) || HookBases.Contains(method.DeclaringType)) continue;
                    if (!EffectScopes.IsTurnBoundaryHook(method.Name) || !HookBases.Contains(method.GetBaseDefinition().DeclaringType)) continue;
                    MethodInfo declared = Declared(method);
                    (HookPatching.CanWatch(declared) ? found : shared).Add(declared);
                }
            }
            catch (Exception e)
            {
                Tracker.Note($"effect sources: can't look at {type.FullName}: {e.Message}");
            }
        }
        generic = shared.Count;
        return found.ToList();
    }

    /// <summary>Harmony won't patch an inherited method reflected through a subclass: go back to where it's declared.</summary>
    private static MethodInfo Declared(MethodInfo method) =>
        method.DeclaringType!.GetMethods(Instance | BindingFlags.DeclaredOnly).Single(d => d.MetadataToken == method.MetadataToken);

    private static int Patch(Harmony harmony, IEnumerable<MethodInfo> methods, string prefix, string finalizer)
    {
        var enter = new HarmonyMethod(typeof(EffectSources).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static));
        var leave = new HarmonyMethod(typeof(EffectSources).GetMethod(finalizer, BindingFlags.NonPublic | BindingFlags.Static));
        int patched = 0, failed = 0;
        foreach (MethodInfo method in methods)
        {
            try
            {
                harmony.Patch(method, prefix: enter, finalizer: leave);
                patched++;
            }
            catch (Exception e)
            {
                if (++failed <= 5) Tracker.Note($"effect sources: can't watch {method.DeclaringType?.FullName}.{method.Name}: {e.Message}");
            }
        }
        return patched;
    }

    private static void EnterEffect(AbstractModel __instance, out EffectScopes.Frame? __state) => __state = Scopes.EnterEffect(__instance);

    private static void LeaveEffect(EffectScopes.Frame? __state, Task? __result) => Scopes.LeaveEffect(__state, __result);

    private static void EnterDamage(out EffectScopes.Frame? __state) => __state = Scopes.EnterDamage();

    private static void LeaveDamage(EffectScopes.Frame? __state, Task? __result) => Scopes.LeaveDamage(__state, __result);

    private static void EnterKill(IReadOnlyCollection<Creature> creatures, out EffectScopes.Frame? __state)
    {
        __state = Scopes.EnterKill(out object? effect);
        try { Tracker.OnDirectKill(creatures, effect as AbstractModel); }
        catch (Exception e) { Tracker.LogError("direct kill", e); }
    }

    private static void LeaveKill(EffectScopes.Frame? __state, Task? __result) => Scopes.LeaveKill(__state, __result);

    public static string InstanceId(AbstractModel effect) => $"{effect.Id.Entry} #{RuntimeHelpers.GetHashCode(effect):x}";
}
