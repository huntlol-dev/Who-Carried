namespace WhoCarried.Core;

public static class SourceArt
{
    public const string Card = "card:", Relic = "relic:", Potion = "potion:", Orb = "orb:";

    public const string Model = "model:";

    public static string Readable(string id, string? kindWord = null)
    {
        string name = id.Contains('-') ? id[(id.IndexOf('-') + 1)..] : id;
        List<string> words = name.Split('_', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count > 1 && !string.IsNullOrEmpty(kindWord) && string.Equals(words[^1], kindWord, StringComparison.OrdinalIgnoreCase))
            words.RemoveAt(words.Count - 1);
        return string.Join(" ", words.Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    }

    public static string? Key(string sourceKey)
    {
        int colon = sourceKey.IndexOf(':');
        if (colon < 0) return null;
        string kind = sourceKey[..colon], id = sourceKey[(colon + 1)..];
        if (id.Length == 0) return null;
        return kind switch
        {
            nameof(SourceKind.Card) => Card + id,
            nameof(SourceKind.Relic) => Relic + id,
            nameof(SourceKind.Potion) => Potion + id,
            nameof(SourceKind.Power) => DebuffBuilder.IconPrefix + id,
            nameof(SourceKind.Orb) => Orb + id,
            nameof(SourceKind.Other) => Model + id,
            nameof(SourceKind.Pet) when id.Contains(Attribution.ViaSeparator) =>
                Card + id[(id.IndexOf(Attribution.ViaSeparator) + 1)..],
            _ => null,
        };
    }
}
