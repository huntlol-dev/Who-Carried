using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using WhoCarried.Core;

namespace WhoCarried.Game;

internal static class FactsExtractor
{
    public static DamageFacts Extract(PlayerChoiceContext? context, Creature? dealer, DamageResult result,
                                      Creature target, CardModel? cardSource, AbstractModel? effect = null) =>
        new(
            HpRemoved: result.UnblockedDamage,
            Blocked: result.BlockedDamage,
            TargetIsEnemy: target.IsEnemy,
            TargetPlayerId: PlayerIdOf(target),
            DealerPlayerId: PlayerIdOf(dealer),
            Pet: dealer is { IsPet: true } ? new SourceCandidate(PetSource(dealer), dealer.PetOwner?.NetId) : null,
            Card: cardSource != null ? Candidate(cardSource) : null,
            StackTop: StackTop(context),
            Fallback: dealer == null ? PoisonFallback(target) : dealer.Player != null ? SelfFire.Recent(dealer.Player.NetId) : null,
            Effect: dealer == null && effect != null ? Safe(() => Candidate(effect)) : null,
            TargetHpInfinite: HpInfinite(target));

    public static ulong? PlayerIdOf(Creature? creature) => creature?.Player?.NetId ?? creature?.PetOwner?.NetId;

    public static bool HpInfinite(Creature creature)
    {
        try { return creature.HpDisplay.IsInfinite(); }
        catch (Exception) { return false; }
    }
    public static SourceCandidate Candidate(AbstractModel model)
    {
        string id = model.Id.Entry;
        return model switch
        {
            CardModel card => new(new SourceRef(SourceKind.Card, id, GameText.Title(card.TitleLocString, id)),
                Safe(() => GameCompat.CardOwner(card)?.NetId)),
            PowerModel power => new(new SourceRef(SourceKind.Power, id, GameText.Title(power.Title, id)),
                Safe(() => PlayerIdOf(power.Applier) ?? PlayerIdOf(power.Owner))),
            RelicModel relic => new(new SourceRef(SourceKind.Relic, id, GameText.Title(relic.Title, id)),
                Safe(() => relic.Owner?.NetId)),
            PotionModel potion => new(new SourceRef(SourceKind.Potion, id, GameText.Title(potion.Title, id)),
                Safe(() => potion.Owner?.NetId)),
            OrbModel orb => new(new SourceRef(SourceKind.Orb, id, GameText.Title(orb.Title, id)),
                Safe(() => orb.Owner?.NetId)),
            MonsterModel monster => new(new SourceRef(SourceKind.Monster, id, GameText.Title(monster.Title, id)), null),
            _ => Modded(model, id),
        };
    }

    private static SourceCandidate Modded(AbstractModel model, string id)
    {
        Type type = model.GetType();
        string readable = SourceArt.Readable(id, Models.KindWord(model));
        string label = Safe(() => type.GetProperty("Title")?.GetValue(model) is LocString title ? GameText.Title(title, readable) : null) ?? readable;
        ulong? owner = Safe(() => type.GetProperty("Owner")?.GetValue(model) switch
        {
            Player player => (ulong?)player.NetId,
            Creature creature => PlayerIdOf(creature),
            _ => null,
        });
        return new SourceCandidate(new SourceRef(SourceKind.Other, id, label), owner);
    }

    /// <summary>
    /// The model that started this damage: the top of the context's model stack (LastInvolvedModel on every game
    /// version). Some effects (things that fire when you're hit) run in a hook context that names its model without
    /// pushing it, so fall back to that.
    /// </summary>
    public static SourceCandidate? StackTop(PlayerChoiceContext? context)
    {
        AbstractModel? top = Safe(() => context?.LastInvolvedModel)
                             ?? (context as HookPlayerChoiceContext)?.Source;
        return top == null ? null : Candidate(top);
    }

    private static SourceCandidate? PoisonFallback(Creature target)
    {
        PoisonPower? poison = target.GetPower<PoisonPower>();
        return poison == null ? null : Candidate(poison);
    }

    public static PoisonPower? PoisonTick(DamageFacts facts, Creature? dealer, Creature target, AbstractModel? effect)
    {
        PoisonPower? poison = target.GetPower<PoisonPower>();
        bool? effectIsPoison = effect == null ? null : ReferenceEquals(effect, poison);
        return poison != null && Attribution.IsPileTick(facts, dealer != null, effectIsPoison) ? poison : null;
    }

    private static SourceRef PetSource(Creature pet)
    {
        string name = Safe(() => pet.Name) ?? "";
        string id = pet.Monster?.Id.Entry ?? name;
        return new SourceRef(SourceKind.Pet, id, string.IsNullOrWhiteSpace(name) ? id : name);
    }

    private static T? Safe<T>(Func<T?> get)
    {
        try { return get(); }
        catch (Exception) { return default; }
    }
}
