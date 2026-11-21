namespace WhoCarried.Core;

public static class HpCut
{
    public static int Amount(int currentHp, decimal newHp) =>
        currentHp <= 0 ? 0 : Math.Max(0, currentHp - (int)Math.Max(0m, Math.Ceiling(newHp)));
}
