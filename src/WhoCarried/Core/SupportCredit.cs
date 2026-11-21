namespace WhoCarried.Core;

public static class SupportCredit
{
    public static ulong? Giver(ulong? named, ulong? turnEffect, IReadOnlyCollection<ulong>? midEffect, ulong? actionOwner,
                               bool cardsCount = true)
    {
        if (named != null) return named;
        if (turnEffect != null) return turnEffect;
        if (!cardsCount) return null;
        if (midEffect == null) return actionOwner;
        return midEffect.Count == 1 ? midEffect.First() : null;
    }
}
