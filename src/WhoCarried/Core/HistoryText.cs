using System.Globalization;
using WhoCarried.Localization;

namespace WhoCarried.Core;

/// <summary>The history page's dates and counts, in the game's language. Numbers use the invariant culture.</summary>
public static class HistoryText
{
    // The month and weekday names are looked up by number; split so LocalizationTests' literal-key scan does not read
    // the prefix alone as a key (it checks those families on its own).
    private const string Prefix = "WHO_CARRIED" + ".history.";

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    public static string Day(DateTime started, DateTime today) => HistoryList.GroupOf(started, today).Kind switch
    {
        DateGroupKind.Today => Loc.Text("WHO_CARRIED.history.today"),
        DateGroupKind.Yesterday => Loc.Text("WHO_CARRIED.history.yesterday"),
        _ => Loc.Text("WHO_CARRIED.history.day", Loc.Text(Prefix + "weekday_short." + (int)started.DayOfWeek),
            Number(started.Day), Loc.Text(Prefix + "month_short." + started.Month)),
    };

    public static string LongDate(DateTime started) =>
        Loc.Text("WHO_CARRIED.history.long_date", Loc.Text(Prefix + "weekday." + (int)started.DayOfWeek),
            Number(started.Day), Loc.Text(Prefix + "month." + started.Month));

    public static string Group(DateGroup group, DateTime today) => group.Kind switch
    {
        DateGroupKind.Today => Loc.Text("WHO_CARRIED.history.today"),
        DateGroupKind.Yesterday => Loc.Text("WHO_CARRIED.history.yesterday"),
        DateGroupKind.Last7Days => Loc.Text("WHO_CARRIED.history.last7"),
        _ => group.Year == today.Year
            ? Loc.Text(Prefix + "month." + group.Month)
            : Loc.Text("WHO_CARRIED.history.month_year", Loc.Text(Prefix + "month." + group.Month), Number(group.Year)),
    };

    /// <summary>Always 24-hour.</summary>
    public static string Time(DateTime started) => started.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Runs(int n) => n == 1 ? Loc.Text("WHO_CARRIED.history.run_one") : Loc.Text("WHO_CARRIED.history.runs", Number(n));

    public static string Name(string name) => name.Length == 0 ? Loc.Text("WHO_CARRIED.history.unknown_player") : name;
}
