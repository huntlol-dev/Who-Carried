namespace WhoCarried.Core;

public sealed class EventLog
{
    private readonly object _lock = new();

    public EventLog(string path) => FilePath = path;

    public string FilePath { get; }

    public string PreviousPath => Path.ChangeExtension(FilePath, ".previous" + Path.GetExtension(FilePath));

    public void Reset(string header)
    {
        lock (_lock)
        {
            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            try
            {
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 0) File.Copy(FilePath, PreviousPath, overwrite: true);
            }
            catch (Exception)
            {
            }
            File.WriteAllText(FilePath, header + Environment.NewLine);
        }
    }

    public void Write(string line)
    {
        try
        {
            lock (_lock) File.AppendAllText(FilePath, line + Environment.NewLine);
        }
        catch (Exception)
        {
        }
    }
}
