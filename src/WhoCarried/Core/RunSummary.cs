using System.Globalization;
using System.Text.Json;

namespace WhoCarried.Core;

/// <summary>
/// What a run history list needs from a run, saved as summary.json in its folder: the outcome, the run's facts, and
/// each player's damage, defense totals and deck. Written by the tracker; a reader never needs the game to show it.
/// </summary>
public sealed class RunSummary
{
    public const int CurrentFormat = 1;

    public int Format { get; set; } = CurrentFormat;
    public bool Finished { get; set; }
    public bool? Victory { get; set; }
    public int Floor { get; set; }
    public int Act { get; set; }
    public int Ascension { get; set; }
    public long Seconds { get; set; }

    /// <summary>Keyed by player id, written in invariant digits.</summary>
    public Dictionary<string, PlayerSummary> Players { get; set; } = new();

    public sealed class PlayerSummary
    {
        public int Damage { get; set; }
        public int Taken { get; set; }
        public int Healed { get; set; }
        public int LowestHp { get; set; }
        public int LowestHpMax { get; set; }
        public int Gold { get; set; }
        public List<CardSummary> Deck { get; set; } = new();
    }

    /// <summary>One card id at one upgrade level, and how many copies.</summary>
    public sealed class CardSummary
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public string Type { get; set; } = "";
        public string Rarity { get; set; } = "";
        public int Upgrades { get; set; }
        public int Count { get; set; } = 1;
    }

    public static RunSummary From(RunStats stats, RunFacts? facts,
        IReadOnlyDictionary<ulong, DefenseTotals> defense,
        IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> decks)
    {
        var summary = new RunSummary
        {
            Finished = stats.Finished,
            Victory = stats.Victory,
            Floor = facts?.Floor ?? 0,
            Act = facts?.Act ?? 0,
            Ascension = facts?.Ascension ?? 0,
            Seconds = facts?.Seconds ?? 0,
        };
        foreach ((string key, PlayerTotals totals) in stats.Players)
            summary.Player(key).Damage = totals.DamageDealt;
        foreach ((ulong id, DefenseTotals d) in defense)
        {
            PlayerSummary p = summary.Player(Key(id));
            p.Taken = d.Taken;
            p.Healed = d.Healed;
            p.LowestHp = d.LowestHp;
            p.LowestHpMax = d.LowestHpMax;
            p.Gold = d.Gold;
        }
        foreach ((ulong id, IReadOnlyList<DeckCard> deck) in decks)
        {
            List<CardSummary> grouped = summary.Player(Key(id)).Deck;
            foreach (DeckCard card in deck)
            {
                CardSummary? same = grouped.Find(c => c.Id == card.Id && c.Upgrades == card.UpgradeLevel);
                if (same != null) same.Count++;
                else grouped.Add(new CardSummary
                {
                    Id = card.Id, Label = card.Label, Type = card.Type, Rarity = card.Rarity, Upgrades = card.UpgradeLevel,
                });
            }
        }
        return summary;
    }

    public IReadOnlyDictionary<ulong, DefenseTotals> Defense()
    {
        var result = new Dictionary<ulong, DefenseTotals>();
        foreach ((string key, PlayerSummary p) in Players)
            if (TryId(key, out ulong id))
                result[id] = new DefenseTotals(p.Taken, p.Healed, p.LowestHp, p.LowestHpMax, p.Gold);
        return result;
    }

    /// <summary>Each player's deck with every card repeated Count times, in saved order.</summary>
    public IReadOnlyDictionary<ulong, IReadOnlyList<DeckCard>> Decks()
    {
        var result = new Dictionary<ulong, IReadOnlyList<DeckCard>>();
        foreach ((string key, PlayerSummary p) in Players)
        {
            if (!TryId(key, out ulong id)) continue;
            var cards = new List<DeckCard>();
            foreach (CardSummary c in p.Deck)
                for (int i = 0; i < c.Count; i++)
                    cards.Add(new DeckCard(c.Id, c.Label, c.Type, c.Rarity, c.Upgrades));
            result[id] = cards;
        }
        return result;
    }

    public RunFacts Facts(string seed) => new(Floor, Ascension, Seconds, seed, Act);

    public static void Save(RunSummary summary, string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(summary, WhoCarriedJson.Default.RunSummary));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>The saved summary, or null if missing or unreadable.</summary>
    public static RunSummary? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            RunSummary? summary = JsonSerializer.Deserialize(File.ReadAllText(path), WhoCarriedJson.Default.RunSummary);
            if (summary == null) return null;
            summary.Players ??= new();
            foreach (string key in summary.Players.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList())
                summary.Players.Remove(key);
            foreach (PlayerSummary p in summary.Players.Values)
                p.Deck ??= new();
            return summary;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private PlayerSummary Player(string key)
    {
        if (!Players.TryGetValue(key, out PlayerSummary? p)) Players[key] = p = new PlayerSummary();
        return p;
    }

    private static string Key(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    private static bool TryId(string key, out ulong id) => ulong.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out id);
}
