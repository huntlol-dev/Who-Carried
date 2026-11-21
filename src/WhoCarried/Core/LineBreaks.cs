using System.Text;

namespace WhoCarried.Core;

public static class LineBreaks
{
    private const char NoBreakSpace = ' ', WordJoiner = '⁠';

    public static string KeepTogether(string text)
    {
        var kept = new StringBuilder(text.Length * 2);
        Rune? before = null;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (before is Rune previous && !IsSpace(previous) && !IsSpace(rune) && (Wide(previous) || Wide(rune)))
                kept.Append(WordJoiner);
            if (IsSpace(rune)) kept.Append(NoBreakSpace);
            else kept.Append(rune.ToString());
            before = rune;
        }
        return kept.ToString();
    }

    private static bool IsSpace(Rune rune) => rune.Value == ' ';

    private static bool Wide(Rune rune) => rune.Value >= 0x2E80;
}
