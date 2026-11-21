namespace WhoCarried.Tests.Comments;

public readonly record struct CommentSpan(int Start, int End);

public static class CommentLexer
{
    public static List<CommentSpan> Find(string s)
    {
        List<CommentSpan> found = [];
        int i = 0;
        Code(s, ref i, found, stopAtBrace: false);
        return found;
    }

    static void Code(string s, ref int i, List<CommentSpan> found, bool stopAtBrace)
    {
        int depth = 0;
        while (i < s.Length)
        {
            char c = s[i];
            char next = i + 1 < s.Length ? s[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                int start = i;
                while (i < s.Length && s[i] != '\n') i++;
                int end = i > start && s[i - 1] == '\r' ? i - 1 : i;
                found.Add(new CommentSpan(start, end));
                continue;
            }
            if (c == '/' && next == '*')
            {
                int start = i;
                int close = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = close < 0 ? s.Length : close + 2;
                found.Add(new CommentSpan(start, i));
                continue;
            }
            if (c == '\'')
            {
                i++;
                while (i < s.Length && s[i] != '\'' && s[i] != '\n')
                {
                    if (s[i] == '\\') i++;
                    i++;
                }
                i++;
                continue;
            }
            if (c == '"' || c == '$' || (c == '@' && (next == '"' || next == '$')))
            {
                int j = i;
                int dollars = 0;
                bool verbatim = false;
                while (j < s.Length && (s[j] == '$' || s[j] == '@'))
                {
                    if (s[j] == '$') dollars++;
                    else verbatim = true;
                    j++;
                }
                if (j < s.Length && s[j] == '"')
                {
                    int quotes = 0;
                    while (j + quotes < s.Length && s[j + quotes] == '"') quotes++;
                    if (quotes >= 3 && !verbatim)
                    {
                        i = j + quotes;
                        Raw(s, ref i, found, quotes, dollars);
                    }
                    else
                    {
                        i = j + 1;
                        Quoted(s, ref i, found, verbatim, dollars > 0);
                    }
                    continue;
                }
                i = Math.Max(j, i + 1);
                continue;
            }
            if (stopAtBrace)
            {
                if (c == '{') depth++;
                else if (c == '}')
                {
                    if (depth == 0)
                    {
                        i++;
                        return;
                    }
                    depth--;
                }
            }
            i++;
        }
    }

    static void Quoted(string s, ref int i, List<CommentSpan> found, bool verbatim, bool interpolated)
    {
        while (i < s.Length)
        {
            char c = s[i];
            char next = i + 1 < s.Length ? s[i + 1] : '\0';
            if (!verbatim && c == '\\')
            {
                i += 2;
                continue;
            }
            if (c == '"')
            {
                if (verbatim && next == '"')
                {
                    i += 2;
                    continue;
                }
                i++;
                return;
            }
            if (interpolated && c == '{')
            {
                if (next == '{')
                {
                    i += 2;
                    continue;
                }
                i++;
                Code(s, ref i, found, stopAtBrace: true);
                continue;
            }
            if (!verbatim && c == '\n') return;
            i++;
        }
    }

    static void Raw(string s, ref int i, List<CommentSpan> found, int quotes, int dollars)
    {
        while (i < s.Length)
        {
            if (s[i] == '"')
            {
                int run = 0;
                while (i + run < s.Length && s[i + run] == '"') run++;
                i += run;
                if (run >= quotes) return;
                continue;
            }
            if (dollars > 0 && s[i] == '{')
            {
                int run = 0;
                while (i + run < s.Length && s[i + run] == '{') run++;
                i += run;
                if (run >= dollars)
                {
                    Code(s, ref i, found, stopAtBrace: true);
                    int closing = 1;
                    while (closing < dollars && i < s.Length && s[i] == '}')
                    {
                        i++;
                        closing++;
                    }
                }
                continue;
            }
            i++;
        }
    }
}
