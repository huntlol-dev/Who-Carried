namespace WhoCarried.Core;

public enum SourceKind { Card, Power, Relic, Potion, Orb, Pet, Monster, Other, Unknown }

public sealed record SourceRef(SourceKind Kind, string Id, string Label)
{
    public static SourceRef Unknown => new(SourceKind.Unknown, "UNKNOWN", WhoCarried.Localization.Loc.Text("WHO_CARRIED.sources.unknown"));

    public string Key => $"{Kind}:{Id}";
}

public sealed record SourceCandidate(SourceRef Source, ulong? OwnerId);

public sealed record DamageFacts(
    int HpRemoved,
    int Blocked,
    bool TargetIsEnemy,
    ulong? TargetPlayerId,
    ulong? DealerPlayerId,
    SourceCandidate? Pet,
    SourceCandidate? Card,
    SourceCandidate? StackTop,
    SourceCandidate? Fallback,
    SourceCandidate? Effect = null,
    bool TargetHpInfinite = false);

public sealed record PlayerInfo(ulong NetId, string Name, string Character, string ColorHex, string CharacterId = "");
