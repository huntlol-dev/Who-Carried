using System.Globalization;
using System.Text.Json.Serialization;

namespace WhoCarried.Core;

public enum SupportKind { Energy, Cards, Block, Buffs, Draws, Protection, Healing }

public sealed class SourceTotal
{
    public SourceKind Kind { get; set; }
    public string Label { get; set; } = "";

    public int Amount { get; set; }

    public int BlockRemoved { get; set; }
}

public sealed class EarnedBadge
{
    public string Id { get; set; } = "";
    public string Rarity { get; set; } = "";
}

public sealed class CostTotal
{
    public string Label { get; set; } = "";
    public string Effect { get; set; } = "";
    public int Amount { get; set; }
}

public sealed class PlayerTotals
{
    public int DamageDealt { get; set; }

    public int BlockRemoved { get; set; }

    public int Blocked { get; set; }

    public int PetTanked { get; set; }

    public Dictionary<string, SourceTotal> Sources { get; set; } = new();

    public Dictionary<string, SourceTotal> DebuffsApplied { get; set; } = new();

    public Dictionary<string, SourceTotal> DebuffsReceived { get; set; } = new();

    public Dictionary<string, SourceTotal> DebuffBonus { get; set; } = new();

    public Dictionary<string, SourceTotal> BuffBonus { get; set; } = new();

    [JsonIgnore]
    public int BonusDamage => DebuffBonus.Values.Sum(b => b.Amount) + BuffBonus.Values.Sum(b => b.Amount);

    [JsonIgnore]
    public Dictionary<string, SourceTotal> BonusSources
    {
        get
        {
            var all = new Dictionary<string, SourceTotal>(DebuffBonus);
            foreach ((string key, SourceTotal buff) in BuffBonus)
                all[key] = all.TryGetValue(key, out SourceTotal? debuff)
                    ? new SourceTotal { Kind = debuff.Kind, Label = debuff.Label, Amount = debuff.Amount + buff.Amount }
                    : buff;
            return all;
        }
    }

    public Dictionary<string, SourceTotal> DebuffPrevented { get; set; } = new();

    public Dictionary<string, SourceTotal> HpCut { get; set; } = new();

    public Dictionary<string, SourceTotal> CardsCreated { get; set; } = new();

    public Dictionary<string, SourceTotal> CardGifts { get; set; } = new();

    public Dictionary<string, CostTotal> DebuffCosts { get; set; } = new();

    public int EnergyGiven { get; set; }

    public int CardsGiven { get; set; }

    public int BlockGiven { get; set; }

    public int BuffsGiven { get; set; }

    public int CardsDrawnForTeam { get; set; }

    public int DamagePreventedForTeam { get; set; }

    public int HpHealedForTeam { get; set; }

    public int Given(SupportKind kind) => kind switch
    {
        SupportKind.Energy => EnergyGiven,
        SupportKind.Cards => CardsGiven,
        SupportKind.Block => BlockGiven,
        SupportKind.Buffs => BuffsGiven,
        SupportKind.Draws => CardsDrawnForTeam,
        SupportKind.Protection => DamagePreventedForTeam,
        SupportKind.Healing => HpHealedForTeam,
        _ => 0,
    };

    public int BiggestHit { get; set; }
    public string BiggestHitLabel { get; set; } = "";

    public int LowestHp { get; set; }
    public int LowestHpMax { get; set; }

    public int Deaths { get; set; }

    public List<EarnedBadge> Badges { get; set; } = new();
}

public sealed class FightBucket
{
    public int Act { get; set; }
    public int Floor { get; set; }
    public string Label { get; set; } = "";

    public string Room { get; set; } = "";
    public string EncounterId { get; set; } = "";

    public Dictionary<string, int> DamageByPlayer { get; set; } = new();
}

public sealed class RunStats
{
    public const string UnattributedKey = "unattributed";

    public const string CostTaken = "taken", CostDealt = "dealt", CostBlock = "block";

    public string RunKey { get; set; } = "";
    public bool Finished { get; set; }
    public bool? Victory { get; set; }
    public Dictionary<string, PlayerTotals> Players { get; set; } = new();
    public List<FightBucket> Fights { get; set; } = new();

    private FightBucket? _openFight;

    public static string KeyFor(ulong? playerId) =>
        playerId.HasValue ? playerId.Value.ToString(CultureInfo.InvariantCulture) : UnattributedKey;

    public PlayerTotals? Get(ulong? playerId) => Players.GetValueOrDefault(KeyFor(playerId));

    public void BeginFight(int act, int floor, string label, string room = "", string encounterId = "")
    {
        _openFight = new FightBucket { Act = act, Floor = floor, Label = label, Room = room, EncounterId = encounterId };
        Fights.Add(_openFight);
    }

    public void EndFight() => _openFight = null;

    public void RecordDamage(ulong? playerId, SourceRef source, int hp, int blocked = 0)
    {
        hp = Math.Max(0, hp);
        blocked = Math.Max(0, blocked);
        if (hp == 0 && blocked == 0) return;
        string key = KeyFor(playerId);
        PlayerTotals totals = GetOrAdd(key);
        totals.DamageDealt += hp;
        totals.BlockRemoved += blocked;
        SourceTotal total = Entry(totals.Sources, source);
        total.Amount += hp;
        total.BlockRemoved += blocked;
        if (hp > totals.BiggestHit)
        {
            totals.BiggestHit = hp;
            totals.BiggestHitLabel = source.Label;
        }
        if (_openFight != null && hp > 0)
            _openFight.DamageByPlayer[key] = _openFight.DamageByPlayer.GetValueOrDefault(key) + hp;
    }

    public void RecordBlocked(ulong playerId, int amount)
    {
        if (amount <= 0) return;
        GetOrAdd(KeyFor(playerId)).Blocked += amount;
    }

    public void RecordPetTanked(ulong playerId, int hp)
    {
        if (hp <= 0) return;
        GetOrAdd(KeyFor(playerId)).PetTanked += hp;
    }

    public bool RecordHp(ulong playerId, int hp, int maxHp)
    {
        if (hp <= 0 || maxHp <= 0) return false;
        PlayerTotals totals = GetOrAdd(KeyFor(playerId));
        if (totals.LowestHpMax > 0 && (long)hp * totals.LowestHpMax >= (long)totals.LowestHp * maxHp) return false;
        totals.LowestHp = hp;
        totals.LowestHpMax = maxHp;
        return true;
    }

    public void RecordDeath(ulong playerId, int count = 1)
    {
        if (count <= 0) return;
        GetOrAdd(KeyFor(playerId)).Deaths += count;
    }

    public void SetBadges(ulong playerId, IEnumerable<EarnedBadge> badges) =>
        GetOrAdd(KeyFor(playerId)).Badges = badges.ToList();

    public void RecordDebuffApplied(ulong playerId, SourceRef debuff, int stacks)
    {
        if (stacks <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).DebuffsApplied, debuff).Amount += stacks;
    }

    public void AdjustDebuffApplied(ulong playerId, SourceRef debuff, int delta)
    {
        if (delta == 0) return;
        Dictionary<string, SourceTotal> applied = GetOrAdd(KeyFor(playerId)).DebuffsApplied;
        SourceTotal entry = Entry(applied, debuff);
        entry.Amount += delta;
        if (entry.Amount <= 0) applied.Remove(debuff.Key);
    }

    public void RecordDebuffReceived(ulong playerId, SourceRef debuff, int stacks)
    {
        if (stacks <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).DebuffsReceived, debuff).Amount += stacks;
    }

    public void RecordDebuffBonus(ulong playerId, SourceRef debuff, int amount)
    {
        if (amount <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).DebuffBonus, debuff).Amount += amount;
    }

    public void RecordBuffBonus(ulong playerId, SourceRef buff, int amount)
    {
        if (amount <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).BuffBonus, buff).Amount += amount;
    }

    public void RecordDebuffPrevented(ulong playerId, SourceRef debuff, int hp)
    {
        if (hp <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).DebuffPrevented, debuff).Amount += hp;
    }

    public void TakeBackDebuffPrevented(ulong playerId, SourceRef debuff, int hp)
    {
        if (hp <= 0 || Get(playerId)?.DebuffPrevented.GetValueOrDefault(debuff.Key) is not SourceTotal total) return;
        total.Amount = Math.Max(0, total.Amount - hp);
    }

    public void RecordHpCut(ulong playerId, SourceRef source, int hp)
    {
        if (hp <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).HpCut, source).Amount += hp;
    }

    public void RecordCardCreated(ulong playerId, SourceRef card, int count = 1)
    {
        if (count <= 0) return;
        Entry(GetOrAdd(KeyFor(playerId)).CardsCreated, card).Amount += count;
    }

    public void RecordCardGeneration(ulong contributor, ulong? recipient, SourceRef card, int count = 1)
    {
        if (count <= 0) return;
        RecordCardCreated(contributor, card, count);
        if (recipient is not ulong to || contributor == to) return;
        Entry(GetOrAdd(KeyFor(contributor)).CardGifts, card).Amount += count;
        RecordSupport(contributor, to, SupportKind.Cards, count);
    }

    public void RecordSupport(ulong giver, ulong recipient, SupportKind kind, int amount)
    {
        if (giver == recipient || amount <= 0) return;
        ChangeSupport(GetOrAdd(KeyFor(giver)), kind, amount);
    }

    public void TakeBackSupport(ulong giver, ulong recipient, SupportKind kind, int amount)
    {
        if (giver == recipient || amount <= 0 || Get(giver) is not PlayerTotals totals) return;
        ChangeSupport(totals, kind, -Math.Min(amount, totals.Given(kind)));
    }

    private static void ChangeSupport(PlayerTotals totals, SupportKind kind, int amount)
    {
        switch (kind)
        {
            case SupportKind.Energy: totals.EnergyGiven += amount; break;
            case SupportKind.Cards: totals.CardsGiven += amount; break;
            case SupportKind.Block: totals.BlockGiven += amount; break;
            case SupportKind.Buffs: totals.BuffsGiven += amount; break;
            case SupportKind.Draws: totals.CardsDrawnForTeam += amount; break;
            case SupportKind.Protection: totals.DamagePreventedForTeam += amount; break;
            case SupportKind.Healing: totals.HpHealedForTeam += amount; break;
        }
    }

    public void RecordDebuffCost(ulong playerId, SourceRef debuff, string effect, int amount)
    {
        if (amount <= 0) return;
        Dictionary<string, CostTotal> costs = GetOrAdd(KeyFor(playerId)).DebuffCosts;
        string key = $"{effect}:{debuff.Key}";
        if (!costs.TryGetValue(key, out CostTotal? cost))
        {
            cost = new CostTotal { Label = debuff.Label, Effect = effect };
            costs[key] = cost;
        }
        cost.Amount += amount;
    }

    private static SourceTotal Entry(Dictionary<string, SourceTotal> into, SourceRef source)
    {
        if (!into.TryGetValue(source.Key, out SourceTotal? total))
        {
            total = new SourceTotal { Kind = source.Kind, Label = source.Label };
            into[source.Key] = total;
        }
        return total;
    }

    private PlayerTotals GetOrAdd(string key)
    {
        if (!Players.TryGetValue(key, out PlayerTotals? totals))
        {
            totals = new PlayerTotals();
            Players[key] = totals;
        }
        return totals;
    }
}
