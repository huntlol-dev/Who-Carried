using System.Globalization;
using WhoCarried.Localization;

namespace WhoCarried.Core;

public sealed record BarRow(string Label, string SubLabel, int Value, double Fraction, double? Share, string ColorHex,
                            string? IconKey = null, int Bonus = 0, int BlockRemoved = 0, string Award = "",
                            IReadOnlyList<BadgeInfo>? Badges = null, string? ArtKey = null, int Deaths = 0)
{
    public IReadOnlyList<BadgeInfo> BadgeList => Badges ?? Array.Empty<BadgeInfo>();
}

public sealed record GivenCard(string Key, string Label, int Given);

public sealed record CardGiftRow(ulong PlayerId, string Label, string ColorHex, string? IconKey,
                                 IReadOnlyList<GivenCard> Cards);

public sealed record KindTotal(string Kind, int Amount, int Sources, string TopLabel, string? TopArtKey);

public sealed record HpCutPart(string Label, int Amount);

public sealed record SourcesView(string PlayerLabel, IReadOnlyList<BarRow> Rows, string ColorHex = RecapBuilder.GreyHex,
                                 string? IconKey = null, IReadOnlyList<KindTotal>? Kinds = null,
                                 IReadOnlyList<HpCutPart>? HpCuts = null)
{
    public IReadOnlyList<KindTotal> KindTotals => Kinds ?? Array.Empty<KindTotal>();
}

public sealed record TimelineSeries(string Label, string ColorHex, IReadOnlyList<int> Values, string? IconKey = null);

public sealed record DefenseRow(string Label, string ColorHex, int Taken, int Blocked, int Healed, string? IconKey = null,
                                int Prevented = 0, string Character = "", int LowestHp = 0, int LowestHpMax = 0,
                                int PetTanked = 0);

public sealed record RunFacts(int Floor, int Ascension, long Seconds, string Seed, int Act = 0);

public sealed record DefenseTotals(int Taken, int Healed, int LowestHp = 0, int LowestHpMax = 0, int Gold = 0);

public sealed record SupportRow(string Label, string ColorHex, string? IconKey, string Character,
                                int Energy, int Cards, int Block, int Buffs, int Draws, int Protection = 0, int Healing = 0)
{
    public bool Any => Energy + Cards + Block + Buffs + Draws + Protection + Healing > 0;
}

public sealed record Highlight(string Label, string Value, string Sub);

public sealed record FightPoint(int Act, int Floor, string Label, string Room = "", string EncounterId = "")
{
    public string HistoryIcon => Room switch
    {
        "boss" => EncounterId,
        "elite" => "elite",
        "unknown" when EncounterId?.EndsWith("_ELITE", StringComparison.Ordinal) == true => "unknown_elite",
        "unknown" => "unknown_monster",
        _ => "monster"
    };
}

public sealed record RecapView(
    string Header,
    IReadOnlyList<BarRow> Overview,
    IReadOnlyList<SourcesView> Sources,
    IReadOnlyList<TimelineSeries> Timeline,
    IReadOnlyList<int> FightActs,
    IReadOnlyList<int> ActStarts,
    IReadOnlyList<FightPoint> FightPoints,
    IReadOnlyList<DefenseRow> Defense,
    IReadOnlyList<Highlight> Highlights,
    bool? Victory,
    IReadOnlyList<DeckView> Decks,
    DebuffsView Debuffs,
    string BonusNote,
    string PreventedNote,
    IReadOnlyList<Award> Awards,
    IReadOnlyList<PlayerBadges>? Badges,
    RunFacts? Facts = null,
    IReadOnlyList<SupportRow>? SupportRows = null,
    IReadOnlyList<CardGiftRow>? CardGiftRows = null)
{
    public bool BadgesKnown => Badges != null;

    public IReadOnlyList<SupportRow> Support => SupportRows ?? Array.Empty<SupportRow>();

    public bool HasSupport => Support.Any(r => r.Any);

    public IReadOnlyList<CardGiftRow> CardGifts => CardGiftRows ?? Array.Empty<CardGiftRow>();

    public bool HasCardGifts => CardGifts.Any(p => p.Cards.Count > 0);
}

public static class RecapBuilder
{
    public const int TopSources = 6;
    public const string GreyHex = "8a8a8a";
    public const string UnattributedLabel = "Unattributed";
    public const string OtherPrefix = "Other";
    public const string NoValue = "—";

    public static string HeaderText(bool? victory, int act, int floor) => victory switch
    {
        true => Loc.Text("WHO_CARRIED.result.victory_floor", floor),
        false => Loc.Text("WHO_CARRIED.result.defeat_floor", floor),
        null => Loc.Text("WHO_CARRIED.result.progress", act, floor),
    };

    public static RecapView Build(
        RunStats stats,
        IReadOnlyList<PlayerInfo> players,
        IReadOnlyDictionary<ulong, DefenseTotals> defense,
        string header,
        bool? victory = null,
        IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>>? decks = null,
        Func<string, string, (string Title, string Description)>? badgeText = null,
        RunFacts? facts = null)
    {
        players = PlayerShades.Assign(players);

        Dictionary<ulong, int> dealt = players.ToDictionary(p => p.NetId, p => stats.Get(p.NetId)?.DamageDealt ?? 0);
        int team = dealt.Values.Sum();
        int unattributed = stats.Get(null)?.DamageDealt ?? 0;
        int max = Math.Max(dealt.Values.DefaultIfEmpty(0).Max(), unattributed);
        List<PlayerInfo> byDamage = players.OrderByDescending(p => dealt[p.NetId]).ToList();
        IReadOnlyList<Award> awards = AwardBuilder.Build(stats, byDamage, defense);
        Dictionary<ulong, List<BadgeInfo>> badges = players.ToDictionary(p => p.NetId, p => Badges(stats.Get(p.NetId), badgeText));

        var overview = byDamage
            .Select(p => new BarRow(p.Name, p.Character, dealt[p.NetId], Fraction(dealt[p.NetId], max),
                team == 0 ? 0 : (double)dealt[p.NetId] / team, p.ColorHex, IconOf(p),
                stats.Get(p.NetId)?.BonusDamage ?? 0,
                stats.Get(p.NetId)?.BlockRemoved ?? 0,
                AwardBuilder.Headline(awards, p.NetId),
                badges[p.NetId],
                Deaths: stats.Get(p.NetId)?.Deaths ?? 0))
            .ToList();
        if (unattributed > 0)
            overview.Add(new BarRow(UnattributedLabel, "", unattributed, Fraction(unattributed, max), null, GreyHex,
                BlockRemoved: stats.Get(null)?.BlockRemoved ?? 0));

        var sources = byDamage
            .Select(p => new SourcesView($"{p.Name} · {p.Character}", SourceRows(stats.Get(p.NetId), p.ColorHex),
                p.ColorHex, IconOf(p), Kinds(stats.Get(p.NetId)), Cuts(stats.Get(p.NetId))))
            .ToList();
        if (unattributed > 0)
            sources.Add(new SourcesView(UnattributedLabel, SourceRows(stats.Get(null), GreyHex), HpCuts: Cuts(stats.Get(null))));

        var timeline = players
            .Select(p => new TimelineSeries(p.Name, p.ColorHex,
                stats.Fights.Select(f => f.DamageByPlayer.GetValueOrDefault(RunStats.KeyFor(p.NetId))).ToList(),
                IconOf(p)))
            .ToList();
        List<int> fightActs = stats.Fights.Select(f => f.Act).ToList();
        List<int> actStarts = Enumerable.Range(1, Math.Max(0, fightActs.Count - 1))
            .Where(i => fightActs[i] != fightActs[i - 1])
            .ToList();
        List<FightPoint> fightPoints = stats.Fights.Select(f => new FightPoint(f.Act, f.Floor, f.Label, f.Room, f.EncounterId)).ToList();

        var defenseRows = players
            .Select(p =>
            {
                (int lowHp, int lowMax) = AwardBuilder.Lowest(stats.Get(p.NetId), defense.GetValueOrDefault(p.NetId)) ?? (0, 0);
                return new DefenseRow(p.Name, p.ColorHex,
                    defense.GetValueOrDefault(p.NetId)?.Taken ?? 0,
                    stats.Get(p.NetId)?.Blocked ?? 0,
                    defense.GetValueOrDefault(p.NetId)?.Healed ?? 0,
                    IconOf(p),
                    stats.Get(p.NetId)?.DebuffPrevented.Values.Sum(b => b.Amount) ?? 0,
                    p.Character, lowHp, lowMax,
                    stats.Get(p.NetId)?.PetTanked ?? 0);
            })
            .ToList();

        List<SupportRow> support = byDamage.Select(p => Support(p, stats.Get(p.NetId))).ToList();

        return new RecapView(header, overview, sources, timeline, fightActs, actStarts, fightPoints, defenseRows,
            Highlights(stats, players, team), victory, DeckBuilder.Build(stats, byDamage, decks, defense),
            DebuffBuilder.Build(stats, byDamage),
            Note(stats, players, t => t.BonusSources, "WHO_CARRIED.summary.bonus_note"),
            Note(stats, players, t => t.DebuffPrevented, "WHO_CARRIED.summary.prevented_note"),
            awards,
            stats.Finished
                ? byDamage.Select(p => new PlayerBadges(p.NetId, p.Name, p.ColorHex, IconOf(p), badges[p.NetId])).ToList()
                : null,
            facts, support, byDamage.Select(p => new CardGiftRow(p.NetId, p.Name, p.ColorHex, IconOf(p),
                GivenCards(stats.Get(p.NetId)))).ToList());
    }

    private static List<BadgeInfo> Badges(PlayerTotals? totals, Func<string, string, (string Title, string Description)>? text) =>
        (totals?.Badges ?? new List<EarnedBadge>())
            .Select(b =>
            {
                (string title, string description) = text?.Invoke(b.Id, b.Rarity) ?? (LogReplay.Pretty(b.Id), "");
                return new BadgeInfo(b.Id, b.Rarity, title, description);
            })
            .OrderBy(b => b.RarityOrder)
            .ToList();

    private static IReadOnlyList<HpCutPart> Cuts(PlayerTotals? t) => t == null
        ? Array.Empty<HpCutPart>()
        : t.HpCut.Values.Where(c => c.Amount > 0).OrderByDescending(c => c.Amount).ThenBy(c => c.Label, StringComparer.Ordinal)
            .Select(c => new HpCutPart(c.Label, c.Amount)).ToList();

    public static string HpCutText(IReadOnlyList<HpCutPart> cuts) => cuts.Count == 0
        ? ""
        : Loc.Text("WHO_CARRIED.sources.hp_cut", JoinAnd(cuts.Select(c => c.Label).ToList()),
            cuts.Sum(c => c.Amount).ToString("N0", CultureInfo.InvariantCulture));

    public static string JoinAnd(IReadOnlyList<string> words) => words.Count switch
    {
        0 => "",
        1 => words[0],
        _ => Loc.Text("WHO_CARRIED.list.and", string.Join(Loc.Text("WHO_CARRIED.list.separator"), words.Take(words.Count - 1)), words[^1]),
    };

    private static string Note(RunStats stats, IReadOnlyList<PlayerInfo> players,
                               Func<PlayerTotals, Dictionary<string, SourceTotal>> pick, string format)
    {
        List<string> debuffs = players
            .SelectMany(p => stats.Get(p.NetId) is PlayerTotals t ? pick(t).Values : Enumerable.Empty<SourceTotal>())
            .Where(b => b.Amount > 0)
            .GroupBy(b => b.Label)
            .OrderByDescending(g => g.Sum(b => b.Amount))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key)
            .ToList();
        return debuffs.Count == 0 ? "" : Loc.Text(format, JoinAnd(debuffs));
    }

    private static List<Highlight> Highlights(RunStats stats, IReadOnlyList<PlayerInfo> players, int team)
    {
        int fights = stats.Fights.Count;
        var list = new List<Highlight>
        {
            new(Loc.Text("WHO_CARRIED.stat.team_damage"), Num(team), Loc.Text(fights == 1 ? "WHO_CARRIED.summary.fight_one" : "WHO_CARRIED.summary.fights", fights)),
        };

        (PlayerInfo Player, SourceTotal Source) top = players
            .SelectMany(p => (stats.Get(p.NetId)?.Sources.Values ?? Enumerable.Empty<SourceTotal>())
                .Select(s => (Player: p, Source: s)))
            .Where(x => x.Source.Amount > 0)
            .OrderByDescending(x => x.Source.Amount)
            .ThenBy(x => x.Source.Label, StringComparer.Ordinal)
            .FirstOrDefault();
        list.Add(top.Source == null
            ? new Highlight(Loc.Text("WHO_CARRIED.summary.top_source"), NoValue, "")
            : new Highlight(Loc.Text("WHO_CARRIED.summary.top_source"), top.Source.Label, $"{Num(top.Source.Amount)} · {top.Player.Name}"));

        HashSet<string> realKeys = players.Select(p => RunStats.KeyFor(p.NetId)).ToHashSet();
        int FightTotal(FightBucket f) => f.DamageByPlayer.Where(kv => realKeys.Contains(kv.Key)).Sum(kv => kv.Value);
        FightBucket? biggest = stats.Fights.OrderByDescending(FightTotal).FirstOrDefault();
        list.Add(biggest == null || FightTotal(biggest) == 0
            ? new Highlight(Loc.Text("WHO_CARRIED.summary.biggest_fight"), NoValue, "")
            : new Highlight(Loc.Text("WHO_CARRIED.summary.biggest_fight"), Num(FightTotal(biggest)), Loc.Text("WHO_CARRIED.summary.fight_act", biggest.Label, biggest.Act)));
        return list;
    }

    private static List<BarRow> SourceRows(PlayerTotals? totals, string colorHex)
    {
        if (totals == null) return new List<BarRow>();
        List<SourceTotal> ordered = totals.Sources.Values
            .OrderByDescending(s => s.Amount)
            .ThenByDescending(s => s.BlockRemoved)
            .ThenBy(s => s.Label, StringComparer.Ordinal)
            .ToList();
        int top = ordered.Count > 0 ? ordered[0].Amount : 0;
        Dictionary<SourceTotal, string> keys = totals.Sources.ToDictionary(kv => kv.Value, kv => kv.Key);
        List<BarRow> rows = ordered.Take(TopSources)
            .Select(s => new BarRow(s.Label, s.Kind.ToString(), s.Amount, Fraction(s.Amount, top), null, colorHex,
                BlockRemoved: s.BlockRemoved, ArtKey: SourceArt.Key(keys[s])))
            .ToList();
        List<SourceTotal> rest = ordered.Skip(TopSources).ToList();
        if (rest.Count > 0)
        {
            int sum = rest.Sum(s => s.Amount);
            rows.Add(new BarRow($"{OtherPrefix} ({rest.Count})", "", sum, Fraction(sum, top), null, GreyHex,
                BlockRemoved: rest.Sum(s => s.BlockRemoved)));
        }
        return rows;
    }

    private static List<KindTotal> Kinds(PlayerTotals? totals)
    {
        if (totals == null) return new List<KindTotal>();
        static string KindOf(SourceKind kind) => kind switch
        {
            SourceKind.Card or SourceKind.Power or SourceKind.Relic or SourceKind.Potion or SourceKind.Orb or SourceKind.Pet => kind.ToString(),
            _ => "Other",
        };
        return totals.Sources
            .Where(kv => kv.Value.Amount > 0)
            .GroupBy(kv => KindOf(kv.Value.Kind))
            .Select(g =>
            {
                KeyValuePair<string, SourceTotal> top = g.OrderByDescending(kv => kv.Value.Amount).ThenBy(kv => kv.Value.Label, StringComparer.Ordinal).First();
                return new KindTotal(g.Key, g.Sum(kv => kv.Value.Amount), g.Count(), top.Value.Label, SourceArt.Key(top.Key));
            })
            .OrderByDescending(k => k.Amount)
            .ThenBy(k => k.Kind, StringComparer.Ordinal)
            .ToList();
    }

    private static string? IconOf(PlayerInfo p) => string.IsNullOrEmpty(p.CharacterId) ? null : p.CharacterId;

    private static IReadOnlyList<GivenCard> GivenCards(PlayerTotals? totals) => totals == null
        ? Array.Empty<GivenCard>()
        : totals.CardGifts.Where(kv => kv.Value.Amount > 0)
            .OrderByDescending(kv => kv.Value.Amount)
            .ThenBy(kv => kv.Value.Label, StringComparer.Ordinal)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new GivenCard(kv.Key, kv.Value.Label, kv.Value.Amount)).ToList();

    private static string Num(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static double Fraction(int value, int max) => max <= 0 ? 0 : Math.Clamp((double)value / max, 0, 1);

    private static SupportRow Support(PlayerInfo p, PlayerTotals? t) =>
        new(p.Name, p.ColorHex, IconOf(p), p.Character, t?.EnergyGiven ?? 0, t?.CardsGiven ?? 0, t?.BlockGiven ?? 0,
            t?.BuffsGiven ?? 0, t?.CardsDrawnForTeam ?? 0, t?.DamagePreventedForTeam ?? 0, t?.HpHealedForTeam ?? 0);
}
