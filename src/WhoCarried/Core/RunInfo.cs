using System.Text.Json;

namespace WhoCarried.Core;

public sealed class RunInfo
{
    public const int CurrentFormat = 2;

    public const string Unknown = "unknown";

    public int Format { get; set; } = CurrentFormat;
    public string RunKey { get; set; } = "";
    public string WhoCarried { get; set; } = Unknown;

    public string GameBuild { get; set; } = Unknown;

    public string Language { get; set; } = Unknown;

    public string LocalPlayer { get; set; } = Unknown;

    public string Profile { get; set; } = Unknown;

    public List<ModVersion> Mods { get; set; } = new();
    public List<PlayerEntry> Players { get; set; } = new();

    public string Written { get; set; } = "";

    public sealed class ModVersion
    {
        public string Id { get; set; } = Unknown;
        public string Version { get; set; } = Unknown;
    }

    public sealed class PlayerEntry
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string CharacterId { get; set; } = "";
        public string CharacterName { get; set; } = "";

        public string Colour { get; set; } = "";
    }

    public static void Save(RunInfo info, string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(info, WhoCarriedJson.Default.RunInfo));
        File.Move(tmp, path, overwrite: true);
    }

    public static RunInfo? Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), WhoCarriedJson.Default.RunInfo) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static string ModsLine(IEnumerable<ModVersion> mods)
    {
        string list = string.Join(", ", mods.Select(m => $"{m.Id} {m.Version}"));
        return "mods: " + (list.Length == 0 ? "none" : list);
    }
}
