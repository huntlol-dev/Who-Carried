using System.Text;
using System.Text.RegularExpressions;

namespace WhoCarried.Tests.Comments;

public sealed record CommentBlock(string Path, int FirstLine, int LastLine, bool WholeLines, string Text, string Context);

public static class SourceComments
{
    static readonly string[] Roots = ["src", "tests", "tools"];
    static readonly string[] OtherExtensions = [".csproj", ".props", ".example", ".ps1"];

    public static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "WhoCarried.sln"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("WhoCarried.sln not found above " + AppContext.BaseDirectory);
    }

    public static IEnumerable<string> Files(string root)
    {
        IEnumerable<string> inRoots = Roots
            .Select(r => Path.Combine(root, r))
            .Where(Directory.Exists)
            .SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories));
        IEnumerable<string> atTop = Directory.EnumerateFiles(root, "*.example");
        return inRoots.Concat(atTop)
            .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || OtherExtensions.Any(e => f.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
            .Where(f => !Segments(f).Any(s => s is "bin" or "obj"))
            .Select(f => Relative(root, f))
            .OrderBy(f => f, StringComparer.Ordinal);
    }

    static string[] Segments(string path) => path.Split('\\', '/');

    static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

    public static List<CommentSpan> Spans(string path, string text)
    {
        if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return CommentLexer.Find(text);
        Regex pattern = path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)
            ? new Regex(@"<#[\s\S]*?#>|(?<=^|[ \t])#[^\r\n]*", RegexOptions.Multiline)
            : new Regex(@"<!--[\s\S]*?-->");
        return pattern.Matches(text).Select(m => new CommentSpan(m.Index, m.Index + m.Length)).ToList();
    }

    public static int CommentLines(string path, string text)
    {
        LineMap map = new(text);
        HashSet<int> lines = [];
        foreach (CommentSpan span in Spans(path, text))
            for (int line = map.LineOf(span.Start); line <= map.LineOf(Math.Max(span.Start, span.End - 1)); line++)
                lines.Add(line);
        return lines.Count;
    }

    public static List<CommentBlock> Blocks(string path, string text)
    {
        LineMap map = new(text);
        List<CommentBlock> blocks = [];
        List<(CommentSpan Span, int First, int Last, bool Whole)> items = Spans(path, text)
            .Select(s => (s, map.LineOf(s.Start), map.LineOf(Math.Max(s.Start, s.End - 1)), map.IsWholeLines(s)))
            .ToList();
        int k = 0;
        while (k < items.Count)
        {
            var first = items[k];
            int last = first.Last;
            int end = k + 1;
            if (first.Whole)
            {
                while (end < items.Count && items[end].Whole && items[end].First == last + 1)
                {
                    last = items[end].Last;
                    end++;
                }
            }
            string body = string.Join("\n", items.Skip(k).Take(end - k).Select(it => text[it.Span.Start..it.Span.End]));
            string context = first.Whole ? map.NextCodeLine(last) : map.Line(first.First).Trim();
            blocks.Add(new CommentBlock(path, first.First + 1, last + 1, first.Whole, body, context));
            k = end;
        }
        return blocks;
    }

    public static string Strip(string path, string text, Func<CommentBlock, bool> remove)
    {
        LineMap map = new(text);
        List<CommentBlock> blocks = Blocks(path, text).Where(remove).ToList();
        if (blocks.Count == 0) return text;
        HashSet<int> firstLines = blocks.Select(b => b.FirstLine - 1).ToHashSet();
        List<CommentSpan> spans = Spans(path, text);
        List<CommentSpan> inline = [];
        HashSet<int> deadLines = [];
        foreach (CommentBlock block in blocks.Where(b => b.WholeLines))
            for (int line = block.FirstLine - 1; line <= block.LastLine - 1; line++)
                deadLines.Add(line);
        foreach (CommentSpan span in spans)
        {
            int line = map.LineOf(span.Start);
            if (!map.IsWholeLines(span) && firstLines.Contains(line)) inline.Add(span);
        }

        StringBuilder cut = new(text);
        foreach (CommentSpan span in inline.OrderByDescending(s => s.Start))
        {
            int start = span.Start;
            while (start > 0 && (cut[start - 1] == ' ' || cut[start - 1] == '\t')) start--;
            bool lineStart = start == 0 || cut[start - 1] == '\n';
            if (lineStart) start = span.Start;
            int end = span.End;
            if (lineStart)
                while (end < cut.Length && (cut[end] == ' ' || cut[end] == '\t')) end++;
            cut.Remove(start, end - start);
        }

        string[] lines = cut.ToString().Split('\n');
        bool[] dead = new bool[lines.Length];
        foreach (int line in deadLines) dead[line] = true;
        foreach (CommentBlock block in blocks.Where(b => b.WholeLines))
        {
            int prev = block.FirstLine - 2;
            while (prev >= 0 && dead[prev]) prev--;
            int next = block.LastLine;
            while (next < lines.Length && dead[next]) next++;
            bool prevOpen = prev < 0 || Blank(lines[prev]) || lines[prev].TrimEnd().EndsWith('{');
            bool nextBlank = next < lines.Length && Blank(lines[next]) && next < lines.Length - 1;
            bool nextClose = next >= lines.Length || lines[next].TrimStart().StartsWith('}');
            if (nextBlank && prevOpen) dead[next] = true;
            else if (prev >= 0 && Blank(lines[prev]) && nextClose) dead[prev] = true;
        }
        return string.Join("\n", lines.Where((_, i) => !dead[i]));
    }

    static bool Blank(string line) => line.Trim().Length == 0;

    public static (string Text, Encoding Encoding) Read(string file)
    {
        byte[] bytes = File.ReadAllBytes(file);
        bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Encoding encoding = new UTF8Encoding(bom);
        return (encoding.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0)), encoding);
    }

    public static void Write(string file, string text, Encoding encoding) => File.WriteAllText(file, text, encoding);

    sealed class LineMap
    {
        readonly string text;
        readonly List<int> starts = [0];

        public LineMap(string text)
        {
            this.text = text;
            for (int i = 0; i < text.Length; i++)
                if (text[i] == '\n') starts.Add(i + 1);
        }

        public int LineOf(int position)
        {
            int index = starts.BinarySearch(position);
            return index >= 0 ? index : ~index - 1;
        }

        public string Line(int line)
        {
            int start = starts[line];
            int end = line + 1 < starts.Count ? starts[line + 1] : text.Length;
            return text[start..end].TrimEnd('\r', '\n');
        }

        public bool IsWholeLines(CommentSpan span)
        {
            int first = LineOf(span.Start);
            int last = LineOf(Math.Max(span.Start, span.End - 1));
            string before = text[starts[first]..span.Start];
            int lineEnd = last + 1 < starts.Count ? starts[last + 1] : text.Length;
            string after = text[span.End..lineEnd];
            return before.Trim().Length == 0 && after.Trim().Length == 0;
        }

        public string NextCodeLine(int after)
        {
            for (int line = after + 1; line < starts.Count; line++)
            {
                string content = Line(line).Trim();
                if (content.Length > 0) return content;
            }
            return "";
        }
    }
}
