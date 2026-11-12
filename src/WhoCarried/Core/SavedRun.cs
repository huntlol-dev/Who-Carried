using System.Globalization;

namespace WhoCarried.Core;

/// <summary>An older run, rebuilt from its folder so the recap can show it again.</summary>
/// <param name="Started">Local time.</param>
/// <param name="DetailsMissing">True when the folder has neither a summary nor a game-saved run: decks and defense are empty.</param>
public sealed record SavedRun(RecapView View, DateTime Started, bool DetailsMissing)
{
    /// <summary>
    /// Null when stats.dat is missing or unreadable. Reading never writes and never throws.
    /// </summary>
    /// <param name="gameRun">The game's own saved run, used only when the folder has no summary.json.</param>
    /// <param name="card">Turns a saved card into today's (name, type, rarity) when the game still has it; identity when null.</param>
    public static SavedRun? Load(string folder, RunHistory? gameRun = null,
        Func<DeckCard, DeckCard>? card = null,
        Func<string, string, (string Title, string Description)>? badgeText = null)
    {
        try
        {
            RunStats? stats = RunStatsStore.Load(Path.Combine(folder, RunFolders.StatsFile));
            if (stats == null) return null;
            stats.Players ??= new();
            stats.Fights ??= new();

            RunInfo? info = null;
            RunSummary? summary = null;
            try { info = RunInfo.Load(Path.Combine(folder, RunFolders.InfoFile)); } catch (Exception) { }
            try { summary = RunSummary.Load(Path.Combine(folder, RunFolders.SummaryFile)); } catch (Exception) { }
            card ??= c => c;

            List<PlayerInfo> players = PlayersOf(info, stats);

            string name = Path.GetFileName(folder.TrimEnd('\\', '/'));
            string runKeySeed = RunFolders.Seed(stats.RunKey ?? "");
            string seed = runKeySeed.Length > 0 ? runKeySeed : name.Length > 16 ? name[16..] : "";
            int lastFightFloor = stats.Fights.Count > 0 ? stats.Fights[^1]?.Floor ?? 0 : 0;

            IReadOnlyDictionary<ulong, DefenseTotals> defense;
            IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> decks;
            RunFacts facts;
            bool missing = false;
            if (summary != null)
            {
                defense = summary.Defense();
                decks = summary.Decks().ToDictionary(kv => kv.Key,
                    kv => (IReadOnlyList<DeckCard>)kv.Value.Select(card).ToList());
                facts = summary.Facts(seed);
            }
            else if (gameRun != null)
            {
                var records = gameRun.Players.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
                defense = records.Values.ToDictionary(r => r.Id,
                    r => new DefenseTotals(r.Taken, r.Healed, r.LowestHp, r.LowestHpMax, r.Gold));
                decks = records.Values.ToDictionary(r => r.Id,
                    r => (IReadOnlyList<DeckCard>)r.Deck.Select(c => card(GameCard(c.CardId, c.Upgrades))).ToList());
                // stats.dat wins on disagreement; the game's saved run (which exists only for a finished run) fills a missing result.
                if (!stats.Finished || stats.Victory == null)
                {
                    stats.Finished = true;
                    stats.Victory = gameRun.Win;
                }
                foreach (RunHistory.PlayerRecord r in records.Values)
                    stats.SetBadges(r.Id, r.Badges ?? Array.Empty<EarnedBadge>());
                foreach (FightBucket fight in stats.Fights.Where(f => f != null && string.IsNullOrEmpty(f.Room)))
                    if (gameRun.Rooms?.GetValueOrDefault(fight.Floor) is "monster" or "elite" or "boss" or "unknown")
                        fight.Room = gameRun.Rooms[fight.Floor];
                int floors = gameRun.Floors > 0 ? gameRun.Floors : lastFightFloor;
                facts = new RunFacts(floors, gameRun.Ascension, gameRun.RunTime,
                    gameRun.Seed.Length > 0 ? gameRun.Seed : seed);
            }
            else
            {
                defense = new Dictionary<ulong, DefenseTotals>();
                decks = new Dictionary<ulong, IReadOnlyList<DeckCard>>();
                facts = new RunFacts(lastFightFloor, 0, 0, seed);
                missing = true;
            }

            bool? victory = stats.Finished ? stats.Victory : null;
            RecapView view = RecapBuilder.Build(stats, players, defense, RecapBuilder.HeaderText(victory, facts.Act, facts.Floor),
                victory, decks, badgeText, facts);

            DateTime started = RunFolders.StartOf(name) ?? RunFolders.LastPlayed(folder).ToLocalTime();
            return new SavedRun(view, started, missing);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static List<PlayerInfo> PlayersOf(RunInfo? info, RunStats stats)
    {
        var players = new List<PlayerInfo>();
        if (info?.Players != null)
        {
            foreach (RunInfo.PlayerEntry? p in info.Players)
            {
                if (p == null || !ulong.TryParse(p.Id, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id)) continue;
                players.Add(new PlayerInfo(id, HistoryText.Name(RunLibrary.CleanName(p.Name)), RunLibrary.CleanName(p.CharacterName),
                    string.IsNullOrEmpty(p.Colour) ? RecapBuilder.GreyHex : p.Colour, p.CharacterId ?? ""));
            }
        }
        if (players.Count > 0) return players;
        foreach (string key in stats.Players.Keys)
            if (ulong.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id))
                players.Add(new PlayerInfo(id, HistoryText.Name(""), "", RecapBuilder.GreyHex));
        return players;
    }

    /// <summary>"CARD.STRIKE" → "STRIKE"; a card the game can't look up keeps a readable name.</summary>
    private static DeckCard GameCard(string id, int upgrades)
    {
        string entry = id.Contains('.') ? id[(id.IndexOf('.') + 1)..] : id;
        return new DeckCard(entry, LogReplay.Pretty(entry), "Other", "Common", upgrades);
    }
}
