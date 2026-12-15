using Godot;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

internal static class RecapTexts
{
    public static string ModName => Loc.Text("WHO_CARRIED.name");

    public static string Name(string label) => label == RecapBuilder.UnattributedLabel
        ? Loc.Text("WHO_CARRIED.sources.unattributed") : Split(label).Name;

    public static string SourceLabel(BarRow row) => IsOther(row)
        ? Loc.Text("WHO_CARRIED.sources.other_count", row.Label[(row.Label.IndexOf('(') + 1)..^1]) : row.Label;

    public static (string Name, string Character) Split(string label)
    {
        int dot = label.IndexOf(" · ", StringComparison.Ordinal);
        return dot < 0 ? (label, "") : (label[..dot], label[(dot + 3)..]);
    }

    public static bool IsOther(BarRow r) => r.Label.StartsWith(RecapBuilder.OtherPrefix + " (", StringComparison.Ordinal);

    public static string SourceKey(BarRow r) => IsOther(r) ? "other" : $"{r.SubLabel}:{r.Label}";

    public static string? PortraitKey(string? characterId) => string.IsNullOrEmpty(characterId) ? null : GameReader.PortraitPrefix + characterId;

    public static string? RoundIconKey(string? characterId) => string.IsNullOrEmpty(characterId) ? null : GameReader.RoundIconPrefix + characterId;

    public static string? EnergyKey(string? characterId) => string.IsNullOrEmpty(characterId) ? null : GameReader.EnergyPrefix + characterId;

    public static (string Text, Color Color) Result(RecapView view) => view.Victory switch
    {
        true => (Loc.Text("WHO_CARRIED.result.victory"), RecapTheme.Gold),
        false => (Loc.Text("WHO_CARRIED.result.defeat"), RecapTheme.Taken),
        null => (Loc.Text("WHO_CARRIED.timeline.act", view.Facts is { Act: > 0 } facts ? facts.Act : view.FightPoints.LastOrDefault()?.Act ?? 1), RecapTheme.Muted),
    };

    public static string Duration(long seconds)
    {
        if (seconds <= 0) return "";
        var time = TimeSpan.FromSeconds(seconds);
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{time.Minutes}:{time.Seconds:00}";
    }

    public static int Floor(RecapView view)
    {
        if (view.Facts is RunFacts f && f.Floor > 0) return f.Floor;
        if (view.FightPoints.LastOrDefault() is FightPoint point) return point.Floor;
        string digits = new(view.Header.Reverse().SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).Reverse().ToArray());
        return int.TryParse(digits, out int floor) ? floor : 0;
    }

    public static int TeamDamage(RecapView view) => view.Overview.Where(r => r.Share != null).Sum(r => r.Value);

    public static Texture2D? AwardArt(Kit k, Award award) => AwardArt(k, award.Title);

    public static Texture2D? AwardArt(Kit k, string title) => title switch
    {
        AwardBuilder.HeavyHitter => GameArt.Get(GameArt.Explosion),
        AwardBuilder.Enabler => k.Icon(DebuffBuilder.IconPrefix + "VULNERABLE_POWER"),
        AwardBuilder.Clutch => GameArt.Get(GameArt.Heart),
        AwardBuilder.Protector => k.Icon(DebuffBuilder.IconPrefix + "WEAK_POWER"),
        AwardBuilder.Wall => GameArt.Get(GameArt.Rampart),
        AwardBuilder.SiegeBreaker => GameArt.Get(GameArt.BrokenBlock),
        AwardBuilder.FightLeader => GameArt.Get(GameArt.Leader),
        AwardBuilder.JackOfAllTrades => GameArt.Get(GameArt.Wrench),
        AwardBuilder.CardFactory => GameArt.Get(GameArt.Factory),
        AwardBuilder.Unscathed => GameArt.Get(GameArt.Blur),
        AwardBuilder.PunchingBag => GameArt.Get(GameArt.Dummy),
        AwardBuilder.Battery => GameArt.Get(GameArt.Lightning),
        AwardBuilder.CarePackage => GameArt.Get(GameArt.Chest),
        AwardBuilder.Bodyguard => GameArt.Get(GameArt.Guarded),
        AwardBuilder.Guardian => GameArt.Get(GameArt.Intercept),
        AwardBuilder.Medic => GameArt.Get(GameArt.Regen),
        AwardBuilder.Coach => GameArt.Get(GameArt.Clipboard),
        AwardBuilder.Playmaker => GameArt.Get(GameArt.Pawn),
        _ => GameArt.Get(GameArt.Trophy),
    };

    public static List<(Control Art, string Text)> Story(Kit k, RecapView view)
    {
        var lines = new List<(Control, string)>();
        Control Icon(Texture2D? texture) => k.Pic(texture, 40, 32);
        BarRow? me = view.Overview.FirstOrDefault(r => r.Share != null);
        int fights = view.FightPoints.Count;
        string fightsText = Loc.Text(fights == 1 ? "WHO_CARRIED.summary.fight_one" : "WHO_CARRIED.summary.fights", fights);
        int floor = Floor(view);
        string last = fights > 0 ? view.FightPoints[^1].Label : "";
        if (me != null)
        {
            string text = view.Victory switch
            {
                true when last.Length > 0 => Loc.Text("WHO_CARRIED.summary.won", last, floor, Kit.Num(me.Value), fightsText),
                false when last.Length > 0 => Loc.Text("WHO_CARRIED.summary.lost", last, floor, Kit.Num(me.Value), fightsText),
                _ => Loc.Text("WHO_CARRIED.summary.progress", floor, Kit.Num(me.Value), fightsText),
            };
            lines.Add((Icon(fights > 0 ? GameArt.Room(view.FightPoints[^1]) : GameArt.Get(GameArt.Floor)), text));
        }
        if (fights > 0 && view.Timeline.Count > 0)
        {
            int best = Enumerable.Range(0, fights).OrderByDescending(i => view.Timeline.Sum(s => s.Values[i])).First();
            int damage = view.Timeline.Sum(s => s.Values[best]);
            if (damage > 0)
                lines.Add((Icon(GameArt.Room(view.FightPoints[best])), Loc.Text("WHO_CARRIED.summary.hardest", view.FightPoints[best].Label, Kit.Num(damage))));
        }
        if (view.Defense.FirstOrDefault() is DefenseRow d && d.LowestHp > 0)
            lines.Add((Icon(GameArt.Get(GameArt.Heart)), Loc.Text("WHO_CARRIED.summary.closest", Kit.Num(d.LowestHp), Kit.Num(d.LowestHpMax))));
        BarRow? top = view.Sources.FirstOrDefault()?.Rows.FirstOrDefault(r => !IsOther(r));
        if (top != null && me != null && me.Value > 0)
        {
            string what = top.SubLabel == nameof(SourceKind.Card) ? Loc.Text("WHO_CARRIED.summary.top_card") : Loc.Text("WHO_CARRIED.summary.top_source");
            lines.Add((k.Thumb(top.ArtKey, top.SubLabel, 40, 32, 1.5f),
                Loc.Text("WHO_CARRIED.summary.source_share", what, top.Label, Math.Round(100.0 * top.Value / me.Value))));
        }
        return lines;
    }
}
