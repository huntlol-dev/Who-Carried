using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using WhoCarried.Core;

namespace WhoCarried.Game;

internal static class AbsorbLayers
{
    private static AbsorbLedger Ledger => Fight.Now.Absorbed;

    public static void Measured(Creature target, decimal before, decimal after, IEnumerable<AbstractModel>? modifiers)
    {
        decimal eaten = before - after;
        if (eaten <= 0m) return;
        List<AbstractModel> acted = Safe(modifiers);
        if (!AbsorbLedger.CountsOn(target.IsEnemy, acted.Any(IsGameContent)))
        {
            Tracker.Note($"caps on {target.Monster?.Id.Entry ?? "?"} ate {(int)eaten} hp ({string.Join(", ", acted.Select(m => m.Id.Entry))}), not counted");
            return;
        }
        Ledger.Add(target, eaten, Layer(acted));
    }

    public static (int Amount, IReadOnlyList<string> Layers) Take(Creature target) => Ledger.Take(target);

    public static void Starting(Creature target) => Ledger.Clear(target);

    private static readonly System.Reflection.Assembly Game = typeof(AbstractModel).Assembly;

    private static bool IsGameContent(AbstractModel model) => model.GetType().Assembly == Game;

    private static List<AbstractModel> Safe(IEnumerable<AbstractModel>? modifiers)
    {
        try { return modifiers?.ToList() ?? new List<AbstractModel>(); }
        catch (Exception) { return new List<AbstractModel>(); }
    }

    private static string? Layer(IReadOnlyList<AbstractModel> acted)
    {
        try { return acted.LastOrDefault()?.Id.Entry; }
        catch (Exception) { return null; }
    }
}
