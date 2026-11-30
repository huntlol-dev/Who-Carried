using WhoCarried.Core;
using WhoCarried.Localization;

namespace WhoCarried.Tests;

public static class HistoryTextTests
{
    private static readonly DateTime Today = new(2026, 11, 9, 12, 0, 0);

    [Test]
    public static void EnglishText()
    {
        Loc.Lookup = null;
        Check.Equal("Sat 7 Nov", HistoryText.Day(new DateTime(2026, 11, 7, 22, 5, 0), Today), "day");
        Check.Equal("Today", HistoryText.Day(new DateTime(2026, 11, 9, 8, 0, 0), Today), "today");
        Check.Equal("Yesterday", HistoryText.Day(new DateTime(2026, 11, 8, 8, 0, 0), Today), "yesterday");
        Check.Equal("Saturday 7 November", HistoryText.LongDate(new DateTime(2026, 11, 7, 22, 5, 0)), "long date");
        Check.Equal("Today", HistoryText.Group(new DateGroup(DateGroupKind.Today), Today), "group today");
        Check.Equal("Last 7 days", HistoryText.Group(new DateGroup(DateGroupKind.Last7Days), Today), "group 7");
        Check.Equal("October", HistoryText.Group(new DateGroup(DateGroupKind.Month, 2026, 10), Today), "this year's month");
        Check.Equal("December 2025", HistoryText.Group(new DateGroup(DateGroupKind.Month, 2025, 12), Today), "other year's month");
        Check.Equal("22:05", HistoryText.Time(new DateTime(2026, 11, 7, 22, 5, 0)), "time");
        Check.Equal("1 run", HistoryText.Runs(1), "one");
        Check.Equal("46 runs", HistoryText.Runs(46), "many");
        Check.Equal("Unknown player", HistoryText.Name(""), "unknown");
        Check.Equal("Jo", HistoryText.Name("Jo"), "known");
    }

    [Test]
    public static void ChineseText()
    {
        try
        {
            var chinese = Loc.Read("zhs");
            Loc.Lookup = key => chinese.GetValueOrDefault(key);
            Check.Equal("11月7日 周六", HistoryText.Day(new DateTime(2026, 11, 7, 22, 5, 0), Today), "day");
            Check.Equal("2025年12月", HistoryText.Group(new DateGroup(DateGroupKind.Month, 2025, 12), Today), "group");
        }
        finally { Loc.Lookup = null; }
    }

    [Test]
    public static void GermanText()
    {
        try
        {
            var german = Loc.Read("deu");
            Loc.Lookup = key => german.GetValueOrDefault(key);
            Check.Equal("Sa., 7. Nov.", HistoryText.Day(new DateTime(2026, 11, 7, 22, 5, 0), Today), "day");
            Check.Equal("Samstag, 7. November", HistoryText.LongDate(new DateTime(2026, 11, 7, 22, 5, 0)), "long date");
            Check.Equal("Dezember 2025", HistoryText.Group(new DateGroup(DateGroupKind.Month, 2025, 12), Today), "group");
            Check.Equal("46 Durchläufe", HistoryText.Runs(46), "many");
        }
        finally { Loc.Lookup = null; }
    }
}
