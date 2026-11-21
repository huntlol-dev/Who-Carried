namespace WhoCarried.Core;

public static class HpLossPhases
{
    public static bool IsSingle(int phases) => phases != 0 && (phases & (phases - 1)) == 0;
}
