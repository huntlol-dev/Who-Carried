namespace WhoCarried.Core;

/// <summary>HP a heal actually gave back: no more than was missing, in whole points like the game's run history.</summary>
public static class Healing
{
    public static int Restored(decimal amount, int currentHp, int maxHp) =>
        amount <= 0m ? 0 : (int)Math.Max(0m, Math.Min(amount, maxHp - currentHp));
}
