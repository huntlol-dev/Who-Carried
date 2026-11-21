namespace WhoCarried.Core;

public static class CardCreationCredit
{
    public static ulong? Resolve(ulong? creator, ulong? recipient, bool observedReaction, ulong? reactionContributor)
    {
        if (creator.HasValue && creator != recipient) return creator;
        return observedReaction ? reactionContributor : creator;
    }
}
