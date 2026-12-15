using System.Text.Json;

namespace WhoCarried.Core;

public sealed record RunHistory(bool Win, int Floors, long StartTime, IReadOnlyList<RunHistory.PlayerRecord> Players,
                                IReadOnlyDictionary<int, string>? Rooms = null, long RunTime = 0, int Ascension = 0,
                                string Seed = "", IReadOnlyDictionary<int, string>? Encounters = null)
{
    public sealed record PlayerRecord(ulong Id, string CharacterId, IReadOnlyList<(string CardId, int Upgrades)> Deck, int Taken,
                                      int Healed, int LowestHp = 0, int LowestHpMax = 0, IReadOnlyList<EarnedBadge>? Badges = null,
                                      int Gold = 0);

    public static RunHistory Parse(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        bool win = root.TryGetProperty("win", out JsonElement w) && w.ValueKind == JsonValueKind.True;
        long start = root.TryGetProperty("start_time", out JsonElement s) && s.TryGetInt64(out long st) ? st : 0;

        var taken = new Dictionary<ulong, int>();
        var healed = new Dictionary<ulong, int>();
        var gold = new Dictionary<ulong, int>();
        var lows = new FloorLows();
        var rooms = new Dictionary<int, string>();
        var encounters = new Dictionary<int, string>();
        int floors = 0;
        bool first = true;
        if (root.TryGetProperty("map_point_history", out JsonElement acts))
        {
            foreach (JsonElement act in acts.EnumerateArray())
            foreach (JsonElement point in act.EnumerateArray())
            {
                floors++;
                if (point.TryGetProperty("map_point_type", out JsonElement type) && type.ValueKind == JsonValueKind.String)
                    rooms[floors] = type.GetString() ?? "";
                if (point.TryGetProperty("rooms", out JsonElement visits) && visits.ValueKind == JsonValueKind.Array)
                {
                    foreach (var visit in visits.EnumerateArray())
                    {
                        if (visit.ValueKind != JsonValueKind.Object || !visit.TryGetProperty("model_id", out var id) ||
                            id.ValueKind != JsonValueKind.String || id.GetString() is not string model ||
                            !model.StartsWith("ENCOUNTER.", StringComparison.Ordinal)) continue;
                        if (encounters.TryAdd(floors, model["ENCOUNTER.".Length..])) continue;
                        encounters.Remove(floors);
                        break;
                    }
                }
                if (point.TryGetProperty("player_stats", out JsonElement stats))
                {
                    foreach (JsonElement p in stats.EnumerateArray())
                    {
                        ulong id = p.GetProperty("player_id").GetUInt64();
                        taken[id] = taken.GetValueOrDefault(id) + Int(p, "damage_taken");
                        gold[id] = gold.GetValueOrDefault(id) + Int(p, "gold_gained");
                        // The run's first point records the starting HP as "healed" (0 -> start HP); that isn't healing.
                        if (!first) healed[id] = healed.GetValueOrDefault(id) + Int(p, "hp_healed");
                        lows.Add(id, Int(p, "current_hp"), Int(p, "max_hp"), Int(p, "damage_taken"));
                    }
                }
                first = false;
            }
        }

        var players = new List<PlayerRecord>();
        if (root.TryGetProperty("players", out JsonElement list))
        {
            foreach (JsonElement p in list.EnumerateArray())
            {
                ulong id = p.GetProperty("id").GetUInt64();
                var deck = new List<(string, int)>();
                if (p.TryGetProperty("deck", out JsonElement cards))
                    foreach (JsonElement c in cards.EnumerateArray())
                        deck.Add((c.GetProperty("id").GetString() ?? "", Int(c, "current_upgrade_level")));
                var badges = new List<EarnedBadge>();
                if (p.TryGetProperty("badges", out JsonElement earned) && earned.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement b in earned.EnumerateArray())
                        badges.Add(new EarnedBadge
                        {
                            Id = b.TryGetProperty("id", out JsonElement bid) ? bid.GetString() ?? "" : "",
                            Rarity = b.TryGetProperty("rarity", out JsonElement r) ? (r.GetString() ?? "").ToLowerInvariant() : "",
                        });
                (int lowHp, int lowMax) = lows.Get(id);
                players.Add(new PlayerRecord(id, p.TryGetProperty("character", out JsonElement ch) ? ch.GetString() ?? "" : "",
                    deck, taken.GetValueOrDefault(id), healed.GetValueOrDefault(id), lowHp, lowMax,
                    badges.Where(b => b.Id.Length > 0).ToList(), gold.GetValueOrDefault(id)));
            }
        }
        long runTime = root.TryGetProperty("run_time", out JsonElement rt) && rt.TryGetInt64(out long t) ? t : 0;
        string seed = root.TryGetProperty("seed", out JsonElement sd) && sd.ValueKind == JsonValueKind.String ? sd.GetString() ?? "" : "";
        return new RunHistory(win, floors, start, players, rooms, runTime, Int(root, "ascension"), seed, encounters);
    }

    public void RestoreRooms(RunStats stats)
    {
        foreach (var fight in stats.Fights)
        {
            if (fight == null) continue;
            if (string.IsNullOrEmpty(fight.Room) && Rooms?.GetValueOrDefault(fight.Floor) is "monster" or "elite" or "boss" or "unknown")
                fight.Room = Rooms[fight.Floor];
            if (string.IsNullOrEmpty(fight.EncounterId) && Encounters?.TryGetValue(fight.Floor, out var id) == true)
                fight.EncounterId = id;
        }
    }

    private static int Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.TryGetInt32(out int i) ? i : 0;
}
