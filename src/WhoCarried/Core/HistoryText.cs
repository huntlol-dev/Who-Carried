using System.Globalization;
using WhoCarried.Localization;

namespace WhoCarried.Core;

/// <summary>The history page's dates and counts, in the game's language. Numbers use the invariant culture.</summary>
public static class HistoryText
{
    // Split so LocalizationTests' literal-key scan does not read the prefix alone as a key.
    private const string Prefix = "WHO_CARRIED" + ".history.";

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    public static string Day(DateTime started, DateTime today) => HistoryList.GroupOf(started, today).Kind switch
    {
        DateGroupKind.Today => Loc.Text(Prefix + "today"),
        DateGroupKind.Yesterday => Loc.Text(Prefix + "yesterday"),
        _ => Loc.Text(Prefix + "day", Loc.Text(Prefix + "weekday_short." + (int)started.DayOfWeek),
            Number(started.Day), Loc.Text(Prefix + "month_short." + started.Month)),
    };

    public static string LongDate(DateTime started) =>
        Loc.Text(Prefix + "long_date", Loc.Text(Prefix + "weekday." + (int)started.DayOfWeek),
            Number(started.Day), Loc.Text(Prefix + "month." + started.Month));

    public static string Group(DateGroup group, DateTime today) => group.Kind switch
    {
        DateGroupKind.Today => Loc.Text(Prefix + "today"),
        DateGroupKind.Yesterday => Loc.Text(Prefix + "yesterday"),
        DateGroupKind.Last7Days => Loc.Text(Prefix + "last7"),
        _ => group.Year == today.Year
            ? Loc.Text(Prefix + "month." + group.Month)
            : Loc.Text(Prefix + "month_year", Loc.Text(Prefix + "month." + group.Month), Number(group.Year)),
    };

    /// <summary>Always 24-hour.</summary>
    public static string Time(DateTime started) => started.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Runs(int n) => n == 1 ? Loc.Text(Prefix + "run_one") : Loc.Text(Prefix + "runs", Number(n));

    public static string Name(string name) => name.Length == 0 ? Loc.Text(Prefix + "unknown_player") : name;
}
