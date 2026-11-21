using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using WhoCarried.Core;

namespace WhoCarried.Game;

internal static class SupportGiver
{
    public static ulong? Find(IRunState? run, ulong? named = null, bool cardsCount = true)
    {
        ulong? turnEffect = EffectSources.Running is AbstractModel effect ? FactsExtractor.Candidate(effect).OwnerId : null;
        IReadOnlyCollection<ulong>? midEffect = MidEffect(run);
        ulong? actionOwner = null;
        // Only asked on a game without the card-effect check; a missing member there shouldn't lose the gift.
        if (midEffect == null)
        {
            try { actionOwner = GameCompat.RunningActionOwner(); }
            catch (Exception) { }
        }
        return SupportCredit.Giver(named, turnEffect, midEffect, actionOwner, cardsCount);
    }

    public static string Running()
    {
        if (EffectSources.Running is AbstractModel effect) return effect.Id.Entry;
        try { return GameCompat.RunningActionSource() ?? "?"; }
        catch (Exception) { return "?"; }
    }

    private static IReadOnlyCollection<ulong>? MidEffect(IRunState? run)
    {
        if (run == null || GameCompat.ExecutingCardOrPotion is not { } executing) return null;
        return run.Players.Where(p => executing(p)).Select(p => p.NetId).ToList();
    }
}
