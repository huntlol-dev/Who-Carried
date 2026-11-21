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

    /// <summary>HP that Weak, Strength loss and teammates' protection kept off enemy hits, worked out per turn (<see cref="TurnKeptOff{TKey}"/>).</summary>
    public TurnKeptOff<Creature> KeptOff { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Per blocker (a pet shares its owner's), who applied each kind on its last hit this turn that carried it (<see cref="TurnSplit{TKey, TSplit}"/>).</summary>
    public TurnSplit<Creature, IReadOnlyList<DebuffBonusTracker.Amplifier>> WeakSplit { get; } = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc cref="WeakSplit"/>
    public TurnSplit<Creature, Tracker.StrengthSplit> StrengthSplit { get; } = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc cref="WeakSplit"/>
    public TurnSplit<Creature, IReadOnlyList<(PowerModel Power, ulong Giver, decimal Multiplier)>> ProtectionSplit { get; } = new(ReferenceEqualityComparer.Instance);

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
