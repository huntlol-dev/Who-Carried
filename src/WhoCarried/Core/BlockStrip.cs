namespace WhoCarried.Core;

public static class BlockStrip
{
    public static int Removed(decimal amount, int block) => amount <= 0m || block <= 0 ? 0 : block - (int)Math.Max(block - amount, 0m);

    public static SourceCandidate? LegacySource(SourceRef? caller, SourceCandidate? effect, SourceCandidate? card)
    {
        if (caller == null) return null;
        if (effect?.Source.Key == caller.Key) return effect;
        return card?.Source.Key == caller.Key ? card : null;
    }
}
