using Godot;
using MegaCrit.Sts2.Core.Models;
using WhoCarried.Core;

namespace WhoCarried.Game;

/// <summary>The game's own saved runs (history\&lt;start time&gt;.run) and its cards, for showing an old run again.</summary>
internal static class GameSavedRuns
{
    private static Dictionary<string, string>? _byName;

    /// <summary>The game's saved run for the start time in a run key ("SEED:1789137571"); null if none, or the key doesn't parse.</summary>
    public static RunHistory? Find(string runKey)
    {
        try
        {
            int colon = runKey.LastIndexOf(':');
            string start = colon >= 0 ? runKey[(colon + 1)..] : "";
            if (start.Length == 0) return null;
            string? path = Files().GetValueOrDefault($"{start}.run");
            return path == null ? null : RunHistory.Parse(File.ReadAllText(path));
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Every *.run under the game's save folder, by file name; the newest wins a tie. Looked for once per game session.</summary>
    private static Dictionary<string, string> Files()
    {
        if (_byName != null) return _byName;
        var found = new Dictionary<string, string>();
        try
        {
            string root = OS.GetUserDataDir(); // %APPDATA%\SlayTheSpire2 on Windows, its equivalents elsewhere
            if (Directory.Exists(root))
                foreach (string path in Directory.EnumerateFiles(root, "*.run", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(path);
                    if (!found.TryGetValue(name, out string? old) || File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(old))
                        found[name] = path;
                }
        }
        catch (Exception)
        {
            // keep what was found
        }
        return _byName = found;
    }

    /// <summary>"CHARACTER.NECROBINDER" → "NECROBINDER".</summary>
    public static string Entry(string id) => id.Contains('.') ? id[(id.IndexOf('.') + 1)..] : id;

    public static CardModel? CardModelFor(string entry)
    {
        try { return ModelDb.GetByIdOrNull<CardModel>(ModelId.Deserialize($"CARD.{entry}")); }
        catch (Exception) { return null; }
    }

    public static DeckCard Card(string id, int upgrades)
    {
        string entry = Entry(id);
        CardModel? model = CardModelFor(entry);
        return model == null
            ? new DeckCard(entry, LogReplay.Pretty(entry), "Other", "Common", upgrades)
            : new DeckCard(entry, GameText.Title(model.TitleLocString, entry), model.Type.ToString(), model.Rarity.ToString(), upgrades);
    }

    /// <summary>Today's label, type and rarity when the game still has the card; the saved ones otherwise.</summary>
    public static DeckCard Today(DeckCard saved)
    {
        CardModel? model = CardModelFor(Entry(saved.Id));
        return model == null
            ? saved
            : saved with { Label = GameText.Title(model.TitleLocString, saved.Id), Type = model.Type.ToString(), Rarity = model.Rarity.ToString() };
    }
}
