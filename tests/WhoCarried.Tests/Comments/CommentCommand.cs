using System.Text;

namespace WhoCarried.Tests.Comments;

public static class CommentCommand
{
    public const string BaselineFile = "tests/WhoCarried.Tests/Comments/comment-baseline.txt";

    public static int Run(string[] args, TextWriter output)
    {
        string root = SourceComments.RepoRoot();
        string verb = args.Length > 0 ? args[0] : "";
        switch (verb)
        {
            case "list":
                return List(root, args.Skip(1).ToArray(), output);
            case "strip":
                return Strip(root, args.Skip(1).ToArray(), output);
            case "baseline":
                return Baseline(root, output, args.Contains("--allow-raise"));
            case "count":
                return Count(root, output);
            default:
                output.WriteLine("usage: comments list [out-file] [path-prefix] | strip --all | strip <ids-file> | baseline | count");
                return 2;
        }
    }

    static int List(string root, string[] args, TextWriter output)
    {
        string? prefix = args.Length > 1 ? args[1] : null;
        StringBuilder report = new();
        int count = 0;
        foreach (string path in SourceComments.Files(root).Where(p => prefix == null || p.StartsWith(prefix, StringComparison.Ordinal)))
        {
            (string text, _) = SourceComments.Read(Path.Combine(root, path));
            foreach (CommentBlock block in SourceComments.Blocks(path, text))
            {
                count++;
                report.Append("### ").Append(block.Path).Append(':').Append(block.FirstLine).Append(block.WholeLines ? "" : " [inline]").Append('\n');
                report.Append(block.Text.Replace("\r", "")).Append('\n');
                report.Append(">> ").Append(block.Context).Append("\n\n");
            }
        }
        if (args.Length > 0) File.WriteAllText(args[0], report.ToString());
        else output.Write(report);
        output.WriteLine($"{count} comment blocks");
        return 0;
    }

    static int Strip(string root, string[] args, TextWriter output)
    {
        if (args.Length == 0)
        {
            output.WriteLine("strip needs --all or a file of ids (one per line: path, or path:first-line of a block)");
            return 2;
        }
        HashSet<string> ids = args[0] == "--all"
            ? []
            : File.ReadAllLines(args[0]).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToHashSet(StringComparer.Ordinal);
        bool all = args[0] == "--all";
        int files = 0;
        foreach (string path in SourceComments.Files(root))
        {
            string full = Path.Combine(root, path);
            (string text, Encoding encoding) = SourceComments.Read(full);
            string stripped = SourceComments.Strip(path, text, b => all || ids.Contains(b.Path) || ids.Contains($"{b.Path}:{b.FirstLine}"));
            if (stripped == text) continue;
            SourceComments.Write(full, stripped, encoding);
            files++;
        }
        output.WriteLine($"stripped comments in {files} files");
        return 0;
    }

    public static Dictionary<string, int> Current(string root)
    {
        Dictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (string path in SourceComments.Files(root))
        {
            (string text, _) = SourceComments.Read(Path.Combine(root, path));
            int lines = SourceComments.CommentLines(path, text);
            if (lines > 0) counts[path] = lines;
        }
        return counts;
    }

    public static Dictionary<string, int> Allowed(string root)
    {
        string file = Path.Combine(root, BaselineFile);
        if (!File.Exists(file)) return new(StringComparer.Ordinal);
        return File.ReadAllLines(file)
            .Where(l => l.Contains('\t'))
            .Select(l => l.Split('\t'))
            .ToDictionary(p => p[0], p => int.Parse(p[1]), StringComparer.Ordinal);
    }

    static int Baseline(string root, TextWriter output, bool allowRaise)
    {
        Dictionary<string, int> current = Current(root);
        Dictionary<string, int> allowed = Allowed(root);
        List<string> raised = current.Where(c => c.Value > allowed.GetValueOrDefault(c.Key)).Select(c => $"{c.Key}: {allowed.GetValueOrDefault(c.Key)} -> {c.Value}").ToList();
        if (raised.Count > 0 && allowRaise)
        {
            output.WriteLine("Raised on purpose (--allow-raise); say why in the commit:");
            foreach (string line in raised) output.WriteLine("  " + line);
        }
        else if (raised.Count > 0)
        {
            output.WriteLine("The baseline only goes down. Delete these new comments, or pass --allow-raise for a deliberate exception:");
            foreach (string line in raised) output.WriteLine("  " + line);
            return 1;
        }
        IEnumerable<string> rows = current.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}\t{c.Value}");
        File.WriteAllText(Path.Combine(root, BaselineFile), string.Join("\n", rows) + (current.Count > 0 ? "\n" : ""));
        output.WriteLine($"baseline: {current.Values.Sum()} comment lines in {current.Count} files (was {allowed.Values.Sum()})");
        return 0;
    }

    static int Count(string root, TextWriter output)
    {
        Dictionary<string, int> current = Current(root);
        output.WriteLine($"{current.Values.Sum()} comment lines in {current.Count} files");
        return 0;
    }
}
