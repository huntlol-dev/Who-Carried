using WhoCarried.Localization;

namespace WhoCarried.Core;

public readonly record struct AttributionResult(ulong? PlayerId, SourceRef Source);

public static class Attribution
{
    public static AttributionResult Resolve(DamageFacts facts)
    {
        if (facts.Pet != null)
        {
            SourceCandidate? trigger = facts.Card ?? facts.StackTop;
            SourceRef pet = facts.Pet.Source;
            SourceRef source = trigger == null || trigger.Source.Kind is SourceKind.Pet or SourceKind.Monster || trigger.Source.Id == pet.Id
                ? pet
                : PetVia(pet, trigger.Source);
            return new AttributionResult(facts.DealerPlayerId ?? facts.Pet.OwnerId, source);
        }
        SourceCandidate? chosen = facts.Card ?? facts.StackTop ?? facts.Effect ?? facts.Fallback;
        return new AttributionResult(facts.DealerPlayerId ?? chosen?.OwnerId, chosen?.Source ?? SourceRef.Unknown);
    }

    public static bool Counts(DamageFacts facts) => !(facts.TargetIsEnemy && facts.TargetHpInfinite);
    public static bool IsPileTick(DamageFacts facts, bool hasDealer, bool? effectIsPile) =>
        !hasDealer && facts.Card == null && facts.StackTop == null && effectIsPile != false;

    public const char ViaSeparator = '>';

    public static SourceRef PetVia(SourceRef pet, SourceRef trigger) =>
        new(SourceKind.Pet, $"{pet.Id}{ViaSeparator}{trigger.Id}", Loc.Text("WHO_CARRIED.sources.pet_via", pet.Label, trigger.Label));

    public static ulong? ResolveApplier(ulong? applierPlayerId, bool applierIsNonPlayer, SourceCandidate? card,
                                        SourceCandidate? stackTop)
    {
        if (applierPlayerId.HasValue) return applierPlayerId;
        if (applierIsNonPlayer) return null;
        return card?.OwnerId ?? stackTop?.OwnerId;
    }
}
