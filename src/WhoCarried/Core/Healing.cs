namespace WhoCarried.Core;

/// <summary>HP a heal actually gave back: no more than was missing, in whole points like the game's run history.</summary>
public static class Healing
{
    public static int Restored(decimal amount, int currentHp, int maxHp) =>
        amount <= 0m ? 0 : (int)Math.Max(0m, Math.Min(amount, maxHp - currentHp));

    /// <summary>Whether the game goes through with a heal: it skips a pet's (not a player's) while the fight is ending.</summary>
    public static bool Lands(bool isPlayer, bool fightEnding) => isPlayer || !fightEnding;

    /// <summary>
    /// HP a stacking heal (Regen) restored, shared by each player's stacks still on it (share i goes with player i).
    /// Stacks no player put on (a relic's, or from before a resume) keep their part, and it goes to nobody.
    /// </summary>
    public static int[] Split(int restored, IReadOnlyList<int> playerStacks, int totalStacks)
    {
        var weights = playerStacks.Select(s => (decimal)Math.Max(0, s)).ToList();
        weights.Add(Math.Max(0, totalStacks - playerStacks.Sum(s => Math.Max(0, s))));
        return DebuffBonus.SplitIndexed(restored, weights).Take(playerStacks.Count).ToArray();
    }
}
