namespace WhoCarried.Core;

public static class Healing
{
    public static int Restored(decimal amount, int currentHp, int maxHp) =>
        amount <= 0m ? 0 : (int)Math.Max(0m, Math.Min(amount, maxHp - currentHp));

    public static bool Lands(bool isPlayer, bool fightEnding) => isPlayer || !fightEnding;

    public static int[] Split(int restored, IReadOnlyList<int> playerStacks, int totalStacks)
    {
        var weights = playerStacks.Select(s => (decimal)Math.Max(0, s)).ToList();
        weights.Add(Math.Max(0, totalStacks - playerStacks.Sum(s => Math.Max(0, s))));
        return DebuffBonus.SplitIndexed(restored, weights).Take(playerStacks.Count).ToArray();
    }
}
