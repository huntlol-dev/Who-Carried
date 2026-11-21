using System.Globalization;
using WhoCarried.Localization;

namespace WhoCarried.Core;

public sealed record BadgeInfo(string Id, string Rarity, string Title, string Description)
{
    public const string IconPrefix = "badge:";
    public const string BasePrefix = "badge-base:";

    public string IconKey => IconPrefix + Id;

    public string BaseKey => BasePrefix + Rarity;

    public int RarityOrder => Rarity switch { "gold" => 0, "silver" => 1, "bronze" => 2, _ => 3 };
}

public sealed record PlayerBadges(ulong PlayerId, string Name, string ColorHex, string? IconKey, IReadOnlyList<BadgeInfo> Badges);

public sealed record Award(string Title, ulong PlayerId, string PlayerName, string ColorHex, string? IconKey, string Value,
                           string Detail);

public static class AwardBuilder
{
    public const double ClutchShare = 0.3;

    public const int MinCardsCreated = 5;

    public const int MinSources = 5;

    public const int MinEnergyGiven = 2, MinCardsGiven = 3, MinBlockGiven = 10, MinBuffsGiven = 3, MinDrawsGiven = 3, MinProtectionGiven = 10, MinHealingGiven = 10;

    public const string Clutch = "WHO_CARRIED.award.clutch", HeavyHitter = "WHO_CARRIED.award.heavy_hitter", Enabler = "WHO_CARRIED.award.enabler", Protector = "WHO_CARRIED.award.protector",
        Wall = "WHO_CARRIED.award.wall", SiegeBreaker = "WHO_CARRIED.award.siege_breaker", FightLeader = "WHO_CARRIED.award.fight_leader", JackOfAllTrades = "WHO_CARRIED.award.jack_of_all_trades",
        CardFactory = "WHO_CARRIED.award.card_factory", Unscathed = "WHO_CARRIED.award.unscathed", PunchingBag = "WHO_CARRIED.award.punching_bag",
        Battery = "WHO_CARRIED.award.battery", CarePackage = "WHO_CARRIED.award.care_package", Bodyguard = "WHO_CARRIED.award.bodyguard", Guardian = "WHO_CARRIED.award.guardian", Medic = "WHO_CARRIED.award.medic",
        Coach = "WHO_CARRIED.award.coach", Playmaker = "WHO_CARRIED.award.playmaker";

    private static readonly (string Title, SupportKind Kind, int Min, string Detail)[] SupportAwards =
    {
        (Battery, SupportKind.Energy, MinEnergyGiven, "WHO_CARRIED.award.battery_detail"),
        (CarePackage, SupportKind.Cards, MinCardsGiven, "WHO_CARRIED.award.care_package_detail"),
        (Bodyguard, SupportKind.Block, MinBlockGiven, "WHO_CARRIED.award.bodyguard_detail"),
        (Guardian, SupportKind.Protection, MinProtectionGiven, "WHO_CARRIED.award.guardian_detail"),
        (Medic, SupportKind.Healing, MinHealingGiven, "WHO_CARRIED.award.medic_detail"),
        (Coach, SupportKind.Buffs, MinBuffsGiven, "WHO_CARRIED.award.coach_detail"),
        (Playmaker, SupportKind.Draws, MinDrawsGiven, "WHO_CARRIED.award.playmaker_detail"),
    };

    public static IReadOnlyList<Award> Build(RunStats stats, IReadOnlyList<PlayerInfo> byRank,
                                             IReadOnlyDictionary<ulong, DefenseTotals> defense)
    {
        var awards = new List<Award>();
        if (byRank.Count == 0) return awards;
        bool team = byRank.Count >= 2;
        PlayerTotals? T(PlayerInfo p) => stats.Get(p.NetId);

        void Give(string title, PlayerInfo? p, string value, string detail)
        {
            if (p != null) awards.Add(new Award(title, p.NetId, p.Name, p.ColorHex, IconOf(p), value, detail));
        }

        PlayerInfo? hitter = Most(byRank, p => T(p)?.BiggestHit ?? 0);
        if (hitter != null)
            Give(HeavyHitter, hitter, Num(T(hitter)!.BiggestHit), Loc.Text("WHO_CARRIED.award.heavy_hitter_detail", T(hitter)!.BiggestHitLabel));

        PlayerInfo? enabler = team ? Most(byRank, p => T(p)?.BonusDamage ?? 0) : null;
        if (enabler != null)
            Give(Enabler, enabler, "+" + Num(T(enabler)!.BonusDamage),
                Loc.Text("WHO_CARRIED.award.enabler_detail", RecapBuilder.JoinAnd(Labels(T(enabler)!.BonusSources))));

        (PlayerInfo Player, int Hp, int Max)? low = null;
        foreach (PlayerInfo p in byRank)
        {
            if (Lowest(T(p), defense.GetValueOrDefault(p.NetId)) is not (int hp, int max)) continue;
            if (low is not (_, int bestHp, int bestMax) || (long)hp * bestMax < (long)bestHp * max) low = (p, hp, max);
        }
        if (low is (PlayerInfo lowPlayer, int lowHp, int lowMax) && lowHp <= lowMax * ClutchShare)
            Give(Clutch, lowPlayer, Loc.Text("WHO_CARRIED.award.hp", Num(lowHp)), Loc.Text("WHO_CARRIED.award.clutch_detail", Num(lowMax)));

        if (!team) return awards;

        PlayerInfo? protector = Most(byRank, p => Sum(T(p)?.DebuffPrevented));
        if (protector != null)
            Give(Protector, protector, Num(Sum(T(protector)!.DebuffPrevented)),
                Loc.Text("WHO_CARRIED.award.protector_detail", RecapBuilder.JoinAnd(Labels(T(protector)!.DebuffPrevented))));

        foreach ((string title, SupportKind kind, int min, string detail) in SupportAwards)
        {
            PlayerInfo? giver = Most(byRank, p => T(p)?.Given(kind) ?? 0);
            if (giver != null && T(giver)!.Given(kind) >= min) Give(title, giver, Num(T(giver)!.Given(kind)), Loc.Text(detail));
        }

        PlayerInfo? wall = Most(byRank, p => T(p)?.Blocked ?? 0);
        if (wall != null) Give(Wall, wall, Num(T(wall)!.Blocked), Loc.Text("WHO_CARRIED.award.wall_detail"));

        PlayerInfo? breaker = Most(byRank, p => T(p)?.BlockRemoved ?? 0);
        if (breaker != null) Give(SiegeBreaker, breaker, Num(T(breaker)!.BlockRemoved), Loc.Text("WHO_CARRIED.award.siege_breaker_detail"));

        Dictionary<ulong, int> led = FightsLed(stats, byRank);
        PlayerInfo? leader = Most(byRank, p => led.GetValueOrDefault(p.NetId));
        if (leader != null)
            Give(FightLeader, leader, Loc.Text("WHO_CARRIED.award.ratio", led[leader.NetId], stats.Fights.Count), Loc.Text("WHO_CARRIED.award.fight_leader_detail"));

        int SourceCount(PlayerInfo p) => T(p)?.Sources.Values.Count(s => s.Amount > 0) ?? 0;
        PlayerInfo? jack = Most(byRank, p => SourceCount(p));
        if (jack != null && SourceCount(jack) >= MinSources)
            Give(JackOfAllTrades, jack, Num(SourceCount(jack)), Loc.Text("WHO_CARRIED.award.jack_of_all_trades_detail"));

        PlayerInfo? factory = Most(byRank, p => Sum(T(p)?.CardsCreated));
        if (factory != null && Sum(T(factory)!.CardsCreated) >= MinCardsCreated)
            Give(CardFactory, factory, Num(Sum(T(factory)!.CardsCreated)),
                Loc.Text("WHO_CARRIED.award.card_factory_detail", Labels(T(factory)!.CardsCreated)[0]));

        if (byRank.All(p => defense.ContainsKey(p.NetId)) && byRank.Select(p => defense[p.NetId].Taken).Distinct().Count() > 1)
        {
            PlayerInfo least = byRank.OrderBy(p => defense[p.NetId].Taken).First();
            PlayerInfo most = Most(byRank, p => defense[p.NetId].Taken)!;
            Give(Unscathed, least, Num(defense[least.NetId].Taken), Loc.Text("WHO_CARRIED.award.unscathed_detail"));
            Give(PunchingBag, most, Num(defense[most.NetId].Taken), Loc.Text("WHO_CARRIED.award.punching_bag_detail"));
        }
        return awards;
    }

    public static string Headline(IReadOnlyList<Award> awards, ulong playerId) =>
        awards.FirstOrDefault(a => a.PlayerId == playerId)?.Title ?? "";

    public static (int Hp, int Max)? Lowest(PlayerTotals? totals, DefenseTotals? floors)
    {
        (int Hp, int Max)? best = null;
        foreach ((int hp, int max) in new[] { (totals?.LowestHp ?? 0, totals?.LowestHpMax ?? 0), (floors?.LowestHp ?? 0, floors?.LowestHpMax ?? 0) })
        {
            if (hp <= 0 || max <= 0) continue;
            if (best is not (int bh, int bm) || (long)hp * bm < (long)bh * max) best = (hp, max);
        }
        return best;
    }

    private static Dictionary<ulong, int> FightsLed(RunStats stats, IReadOnlyList<PlayerInfo> players)
    {
        var led = new Dictionary<ulong, int>();
        foreach (FightBucket fight in stats.Fights)
        {
            List<(ulong Id, int Damage)> ranked = players
                .Select(p => (p.NetId, fight.DamageByPlayer.GetValueOrDefault(RunStats.KeyFor(p.NetId))))
                .OrderByDescending(x => x.Item2)
                .ToList();
            if (ranked[0].Item2 <= 0 || (ranked.Count > 1 && ranked[1].Item2 == ranked[0].Item2)) continue;
            led[ranked[0].Id] = led.GetValueOrDefault(ranked[0].Id) + 1;
        }
        return led;
    }

    private static PlayerInfo? Most(IReadOnlyList<PlayerInfo> players, Func<PlayerInfo, long> value)
    {
        PlayerInfo? best = null;
        long bestValue = 0;
        foreach (PlayerInfo p in players)
        {
            long v = value(p);
            if (v > bestValue)
            {
                best = p;
                bestValue = v;
            }
        }
        return best;
    }

    private static int Sum(Dictionary<string, SourceTotal>? entries) => entries?.Values.Sum(e => e.Amount) ?? 0;

    private static List<string> Labels(Dictionary<string, SourceTotal> entries) =>
        entries.Values.Where(e => e.Amount > 0)
            .GroupBy(e => e.Label)
            .OrderByDescending(g => g.Sum(e => e.Amount))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key)
            .ToList();

    private static string? IconOf(PlayerInfo p) => string.IsNullOrEmpty(p.CharacterId) ? null : p.CharacterId;

    private static string Num(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
