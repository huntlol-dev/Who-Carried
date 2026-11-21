using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using WhoCarried.Core;

namespace WhoCarried.Game;

internal static class SelfFire
{
    private const ulong WindowMs = 3000;

    private static Dictionary<ulong, (AbstractModel Source, ulong At)> Last => Fight.Now.SelfFired;

    public static SourceCandidate? Recent(ulong? player)
    {
        if (player is not ulong id || !Last.TryGetValue(id, out (AbstractModel Source, ulong At) last)) return null;
        if (Time.GetTicksMsec() - last.At > WindowMs) return null;
        try { return FactsExtractor.Candidate(last.Source); }
        catch (Exception) { return null; }
    }

    public static void OnDamageCommand(PlayerChoiceContext? context, Creature? dealer, bool hasCard)
    {
        if (hasCard || dealer?.Player is not { } player) return;
        if (FactsExtractor.StackTop(context) != null) return;
        if (Caller() is AbstractModel source) Last[player.NetId] = (source, Time.GetTicksMsec());
    }

    internal static AbstractModel? Caller()
    {
        foreach (StackFrame frame in new StackTrace(2, false).GetFrames())
        {
            Type? type = frame.GetMethod()?.DeclaringType;
            while (type != null && type.IsDefined(typeof(CompilerGeneratedAttribute), false)) type = type.DeclaringType;
            if (type == null || type.IsAbstract || !typeof(AbstractModel).IsAssignableFrom(type)) continue;
            if (Models.Of(type) is AbstractModel model) return model;
        }
        return null;
    }
}

internal static class Models
{
    private static Dictionary<Type, AbstractModel>? _byType;
    private static Dictionary<string, AbstractModel>? _byEntry;

    public static AbstractModel? Of(Type type)
    {
        if (_byType == null || !_byType.ContainsKey(type)) Build();
        return _byType!.GetValueOrDefault(type);
    }

    public static AbstractModel? OfEntry(string entry)
    {
        if (_byEntry == null || !_byEntry.ContainsKey(entry)) Build();
        return _byEntry!.GetValueOrDefault(entry);
    }

    public static IReadOnlyCollection<Type> Types()
    {
        Build();
        return _byType!.Keys;
    }

    public static Texture2D? Icon(string entry)
    {
        try { return OfEntry(entry) is AbstractModel model ? model.GetType().GetProperty("Icon")?.GetValue(model) as Texture2D : null; }
        catch (Exception) { return null; }
    }

    public static string KindWord(AbstractModel model)
    {
        try
        {
            string name = ModelDb.GetCategoryType(model.GetType()).Name;
            return name.EndsWith("Model", StringComparison.Ordinal) ? name[..^5] : name;
        }
        catch (Exception) { return ""; }
    }

    private static void Build()
    {
        _byType = new Dictionary<Type, AbstractModel>();
        _byEntry = new Dictionary<string, AbstractModel>();
        try
        {
            if (typeof(ModelDb).GetField("_contentById", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) is not System.Collections.IDictionary all) return;
            foreach (object? value in all.Values)
            {
                if (value is not AbstractModel model) continue;
                _byType.TryAdd(model.GetType(), model);
                _byEntry.TryAdd(model.Id.Entry, model);
            }
        }
        catch (Exception e)
        {
            Tracker.LogError("model list", e);
        }
    }
}

[HarmonyPatch]
internal static class DamageCommandPatch
{
    private static IEnumerable<MethodBase> TargetMethods() =>
        typeof(CreatureCmd).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == nameof(CreatureCmd.Damage));

    private static void Prefix(MethodBase __originalMethod, object?[] __args)
    {
        try
        {
            ParameterInfo[] parameters = __originalMethod.GetParameters();
            PlayerChoiceContext? context = null;
            Creature? dealer = null;
            bool hasCard = false;
            for (int i = 0; i < parameters.Length && i < __args.Length; i++)
            {
                switch (parameters[i].Name)
                {
                    case "choiceContext": context = __args[i] as PlayerChoiceContext; break;
                    case "dealer": dealer = __args[i] as Creature; break;
                    case "cardSource": hasCard = __args[i] != null; break;
                }
            }
            SelfFire.OnDamageCommand(context, dealer, hasCard);
        }
        catch (Exception e)
        {
            Tracker.LogError("damage command", e);
        }
    }
}
