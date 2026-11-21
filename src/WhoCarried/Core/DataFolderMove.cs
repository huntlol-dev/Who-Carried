namespace WhoCarried.Core;

public static class DataFolderMove
{
    public static (int Moved, string? Error) Run(string from, string to)
    {
        if (!Directory.Exists(from)) return (0, null);
        int moved = 0;
        string? error = null;
        try
        {
            foreach (string source in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, source));
                try
                {
                    if (File.Exists(target) && File.GetLastWriteTimeUtc(target) >= File.GetLastWriteTimeUtc(source)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Move(source, target, overwrite: true);
                    moved++;
                }
                catch (Exception e)
                {
                    error ??= $"{Path.GetFileName(source)}: {e.Message}";
                }
            }
            RemoveIfEmpty(from);
        }
        catch (Exception e)
        {
            error ??= e.Message;
        }
        return (moved, error);
    }

    private static void RemoveIfEmpty(string dir)
    {
        foreach (string sub in Directory.GetDirectories(dir)) RemoveIfEmpty(sub);
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }
}
