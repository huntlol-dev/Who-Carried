using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using WhoCarried.Core;

namespace WhoCarried.Game;

/// <summary>
/// What the mod remembers about the fight in progress. <see cref="Reset"/> swaps in an empty one as a fight starts and
/// as it ends, so nothing kept for one fight reaches the next and nothing has to be cleared by hand: memory a new rule
/// keeps for a fight belongs here. Memory tied to one enemy or one power (a debuff's stacks) stays with that object
/// instead, since every fight brings new ones.
/// </summary>
internal sealed class Fight
{
    /// <summary>The fight in progress; between fights, an empty one.</summary>
    public static Fight Now { get; private set; } = new();

    public static void Reset() => Now = new Fight();

    /// <summary>Hits a debuff made bigger, waiting for their block to be known (<see cref="DebuffBonusTracker"/>).</summary>
    public Dictionary<Creature, DebuffBonusTracker.PendingHit> BoostedHits { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Lasting Strength players gave each player or pet this fight, by giver (<see cref="StrengthGifts"/>).</summary>
    public Dictionary<Creature, Dictionary<ulong, int>> StrengthGiven { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Who applied each stack of a temporary Strength buff on a player (Flex, Coordinate), by player: the buff names
    /// only its first applier (<see cref="StrengthGifts"/>).
    /// </summary>
    public Dictionary<PowerModel, Dictionary<ulong, int>> TemporaryStrength { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Hits carrying Strength teammates gave the attacker, waiting for their result (<see cref="StrengthGifts"/>).</summary>
    public Dictionary<Creature, GiftedHit> GiftedHits { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Each target's next hit as the game's damage calculation worked it out (<see cref="DebuffBonusTracker"/>).</summary>
    public Dictionary<Creature, DebuffBonusTracker.Calc> Calcs { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Each player's block had enemy hits come without Weak-style debuffs (<see cref="WhatIfBlock{TKey}"/>).</summary>
    public WhatIfBlock<Creature> BlockWithoutWeak { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Each player's block had enemy hits come with their Strength back.</summary>
    public WhatIfBlock<Creature> BlockWithStrength { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Each player's block had enemy hits come without teammates' protective buffs.</summary>
    public WhatIfBlock<Creature> BlockUnprotected { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>The player gained block: none of the what-ifs carries over (<see cref="WhatIfBlock{TKey}.Forget"/>).</summary>
    public void BlockGained(Creature creature)
    {
        BlockWithoutWeak.Forget(creature);
        BlockWithStrength.Forget(creature);
        BlockUnprotected.Forget(creature);
    }

    /// <summary>What mods' armour layers ate on each creature's current hit (<see cref="AbsorbLayers"/>).</summary>
    public AbsorbLedger Absorbed { get; } = new();

    /// <summary>What made each player's last unexplained damage call, and when (<see cref="SelfFire"/>).</summary>
    public Dictionary<ulong, (AbstractModel Source, ulong At)> SelfFired { get; } = new();

    /// <summary>Enemies whose Doom kill is counted, so the kill command that follows doesn't count them again.</summary>
    public HashSet<Creature> DoomKilled { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Each player's lowest HP; kept only if they finish the fight standing.</summary>
    public Dictionary<ulong, (int Hp, int Max)> Lows { get; } = new();

    /// <summary>Players who went down (a co-op revive afterwards isn't a close call).</summary>
    public HashSet<ulong> Fallen { get; } = new();
}
