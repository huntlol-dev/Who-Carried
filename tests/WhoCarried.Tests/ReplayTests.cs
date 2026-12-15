using WhoCarried.Core;

namespace WhoCarried.Tests;

public static class ReplayTests
{
    private static readonly string[] Log =
    {
        "Run Recap v0.1.0 - run SEED1:1789137571 started 2026-09-11 15:39",
        "player 11 = Moth (The Tailor) #5c350f",
        "player 22 = Ironside (The Necrobinder) #ee82ee",
        "[F2 A1] fight start: Toadpoles",
        "[F2 A1] Ironside <- Pet:OSTY (Osty) 12 hp | target TOADPOLE, blocked 3, dealer pet OSTY of Ironside, stack [UNLEASH]",
        "[F2 A1] Moth <- Card:THETAILOR-TRUE_KNIT (True Knit) 0 hp | target SPHERIC_GUARDIAN, blocked 7, dealer player Moth, stack [THETAILOR-TRUE_KNIT]",
        "[F2 A1] Ironside applied 3 DOOM_POWER (Doom) | target TOADPOLE, applier player Ironside, stack [BLIGHT]",
        "[F2 A1] enemy applied 1 WEAK_POWER (Weak) | target TOADPOLE, applier TOADPOLE, stack []",
        "[F2 A1] Moth received 2 FRAIL_POWER (Frail) | applier CORPSE_SLUG",
        "[F2 A1] Ironside prevented 5 via WEAK_POWER (Weak) | CORPSE_SLUG hit Moth for 14.25 (x0.75, block 8)",
        "[F2 A1] Moth +9 bonus via VULNERABLE_POWER (Vulnerable) on Ironside's hit (x1.5, 18 hp)",
        "[F2 A1] Ironside <- Power:DOOM_POWER (Doom) 20 hp | target TOADPOLE, doom kill",
        "[F2 A1] fight end, saved",
        "--- resumed run SEED1:1789137571: 1 fights restored ---",
        "player 11 = Moth (The Tailor) #5c350f",
        "[F51 A4] fight start: The Corrupt Heart [boss]",
        "[F51 A4] Moth <- Card:THETAILOR-GOLD_AXE (Gold Axe) 30 hp | target THE_CORRUPT_HEART, blocked 0, dealer player Moth, stack [THETAILOR-GOLD_AXE]",
        "[F51 A4] fight end, saved",
        "[F51 A4] run ended: victory",
        "[F51 A4] run ended: defeat",
    };

    [Test]
    public static void RepeatedRestoresDiscardAbandonedDamageAndIcons()
    {
        string[] log =
        {
            Log[0], Log[1], Log[3], Log[5], LogReplay.ResumedLine("SEED1:1789137571", 0),
            Log[3], Log[5], LogReplay.ResumedLine("SEED1:1789137571", 0), Log[3], Log[5]
        };
        var replay = LogReplay.Parse(log);
        Check.Equal(1, replay.Stats.Fights.Count, "one fight after two restarts");
        Check.Equal(7, replay.Stats.Get(11)!.BlockRemoved, "only the final attempt counts");
    }

    [Test]
    public static void AHitThatWasNotCountedStaysOutOfAReplay()
    {
        var strike = new SourceRef(SourceKind.Card, "STRIKE_IRONCLAD", "Strike");
        string line = LogReplay.NotCountedLine("Moth", strike, 24, 3, "WATERFALL_GIANT");
        Check.Equal("Moth not counted 24 hp from Card:STRIKE_IRONCLAD (Strike) | target WATERFALL_GIANT, blocked 3, infinite HP",
            line, "line");
        string[] log =
        {
            "player 11 = Moth (The Tailor) #5c350f",
            "[F33 A2] fight start: Waterfall Giant [boss]",
            "[F33 A2] Moth <- Card:STRIKE_IRONCLAD (Strike) 9 hp | target WATERFALL_GIANT, blocked 0, dealer player Moth, stack [STRIKE_IRONCLAD]",
            "[F33 A2] " + line,
            "[F33 A2] fight end, saved",
        };
        PlayerTotals moth = LogReplay.Parse(log).Stats.Get(11)!;
        Check.Equal(9, moth.DamageDealt, "only the counted hit");
        Check.Equal(0, moth.BlockRemoved, "its block isn't counted either");
    }

    [Test]
    public static void ReplayRebuildsStatsWithTodaysRules()
    {
        LogReplay.Result r = LogReplay.Parse(Log, id => id == "UNLEASH" ? "Unleash" : null);
        Check.Equal("SEED1:1789137571", r.RunKey, "run key");
        Check.Equal(2, r.Players.Count, "players listed once, even after a resume");
        Check.Equal("5c350f", r.Players[0].ColorHex, "colour");
        PlayerTotals ironside = r.Stats.Get(22)!;
        Check.Equal(12 + 20, ironside.DamageDealt, "HP removed, doom kill included");
        Check.Equal(3, ironside.BlockRemoved, "block removed");
        Check.Equal(12, ironside.Sources["Pet:OSTY>UNLEASH"].Amount, "Osty via Unleash");
        Check.Equal("Osty via Unleash", ironside.Sources["Pet:OSTY>UNLEASH"].Label, "label from the title lookup");
        Check.Equal(30, r.Stats.Get(11)!.DamageDealt, "a hit fully into block adds no damage…");
        Check.Equal(7, r.Stats.Get(11)!.BlockRemoved, "…but counts as block removed");
        Check.Equal(3, ironside.DebuffsApplied["Power:DOOM_POWER"].Amount, "debuffs applied");
        Check.True(r.Stats.Players.Keys.All(k => k != RunStats.UnattributedKey), "enemy-applied debuffs are skipped");
        Check.Equal(2, r.Stats.Get(11)!.DebuffsReceived["Power:FRAIL_POWER"].Amount, "received");
        Check.Equal(5, ironside.DebuffPrevented["Power:WEAK_POWER"].Amount, "prevented");
        Check.Equal(9, r.Stats.Get(11)!.DebuffBonus["Power:VULNERABLE_POWER"].Amount, "bonus");
        Check.Equal(2, r.Stats.Fights.Count, "fights");
        Check.Equal(4, r.Stats.Fights[1].Act, "act 4");
        Check.Equal("The Corrupt Heart", r.Stats.Fights[1].Label, "room tag isn't part of the name");
        Check.Equal("boss", r.Stats.Fights[1].Room, "room");
        Check.Equal("", r.Stats.Fights[0].Room, "older logs have no room");
        Check.Equal(12 + 20, r.Stats.Fights[0].DamageByPlayer["22"], "fight damage dealt");
        Check.Equal<bool?>(true, r.Victory, "a victory isn't undone by a later defeat");
    }

    [Test]
    public static void ReplayReadsThePetTankingLineItWrites()
    {
        string line = LogReplay.PetTookLine("Ironside", "OSTY", 7, "CORPSE_SLUG");
        Check.Equal("Ironside pet OSTY took 7 hp | dealer CORPSE_SLUG", line, "line");
        string[] log =
        {
            "player 22 = Ironside (The Necrobinder) #ee82ee",
            "[F2 A1] fight start: Toadpoles",
            "[F2 A1] " + line,
            "[F2 A1] " + LogReplay.PetTookLine("Ironside", "OSTY", 5, "TOADPOLE"),
        };
        PlayerTotals ironside = LogReplay.Parse(log).Stats.Get(22)!;
        Check.Equal(12, ironside.PetTanked, "both hits");
        Check.Equal(0, ironside.DamageDealt, "not damage dealt");
    }

    [Test]
    public static void ReplayReadsTheHeaderItWrites()
    {
        string header = LogReplay.HeaderLine("0.2.0", "SEED2:1789237700", new DateTime(2026, 9, 12, 19, 28, 0));
        Check.Equal("Who Carried v0.2.0 - run SEED2:1789237700 started 2026-09-12 19:28", header, "header");
        Check.Equal("SEED2:1789237700", LogReplay.Parse(new[] { header }).RunKey, "run key");
    }

    [Test]
    public static void AResumeUnderANewKeyReplacesTheHeadersKey()
    {
        string[] log =
        {
            LogReplay.HeaderLine("0.2.0", "SEED2:1789237698", new DateTime(2026, 9, 12, 19, 28, 0)),
            LogReplay.ResumedLine("SEED2:1789237700", 18),
        };
        Check.Equal("--- resumed run SEED2:1789237700: 18 fights restored ---", log[1], "resume line");
        Check.Equal("SEED2:1789237700", LogReplay.Parse(log).RunKey, "the latest key wins");
    }

    [Test]
    public static void SplitPoisonAndDoomLinesReplayAsEachPlayersOwn()
    {
        string[] log =
        {
            LogReplay.HeaderLine("0.1.0", "SEED3:1789300000", new DateTime(2026, 9, 13, 20, 0, 0)),
            "player 1 = Ash (The Silent) #76b041",
            "player 2 = Jo (The Necrobinder) #ee82ee",
            "[F3 A1] fight start: Cultist",
            "[F3 A1] Ash <- Power:POISON_POWER (Poison) 5 hp | target CULTIST, blocked 0, dealer null, stack []",
            "[F3 A1] Jo <- Power:POISON_POWER (Poison) 4 hp | target CULTIST, blocked 0, dealer null, stack []",
            "[F3 A1] Ash <- Power:DOOM_POWER (Doom) 19 hp | target CULTIST, doom kill",
            "[F3 A1] Jo <- Power:DOOM_POWER (Doom) 6 hp | target CULTIST, doom kill",
            "[F3 A1] fight end, saved",
        };
        RunStats stats = LogReplay.Parse(log).Stats;
        Check.Equal(5, stats.Get(1)!.Sources["Power:POISON_POWER"].Amount, "Ash's Poison");
        Check.Equal(4, stats.Get(2)!.Sources["Power:POISON_POWER"].Amount, "Jo's Poison");
        Check.Equal(19, stats.Get(1)!.Sources["Power:DOOM_POWER"].Amount, "Ash's Doom");
        Check.Equal(6, stats.Get(2)!.Sources["Power:DOOM_POWER"].Amount, "Jo's Doom");
        Check.Equal(5 + 4 + 19 + 6, stats.Fights[0].DamageByPlayer.Values.Sum(), "the fight's total");
    }

    [Test]
    public static void ADirectKillReplaysAsTheEffectsDamage()
    {
        string[] log =
        {
            LogReplay.HeaderLine("1.2.0", "SEED4:1790115779", new DateTime(2026, 9, 22, 23, 54, 0)),
            "player 1 = Ash (The Guardian) #ca5b5b",
            "player 2 = Jo (The Necrobinder) #ee82ee",
            "[F37 A3] fight start: Battleworn Dummy [unknown]",
            "[F37 A3] Ash <- Power:ZONETHESPIRE-HALLOWED_POWER (Hallowed) 60 hp | target BATTLE_FRIEND_V3, direct kill",
            "[F37 A3] Jo <- Power:ZONETHESPIRE-HALLOWED_POWER (Hallowed) 27 hp | target BATTLE_FRIEND_V3, direct kill",
            "[F37 A3] fight end, saved",
        };
        RunStats stats = LogReplay.Parse(log).Stats;
        Check.Equal(60, stats.Get(1)!.Sources["Power:ZONETHESPIRE-HALLOWED_POWER"].Amount, "Ash's Hallowed");
        Check.Equal(27, stats.Get(2)!.Sources["Power:ZONETHESPIRE-HALLOWED_POWER"].Amount, "Jo's Hallowed");
        Check.Equal("Hallowed", stats.Get(1)!.Sources["Power:ZONETHESPIRE-HALLOWED_POWER"].Label, "label");
    }

    [Test]
    public static void PrettyTurnsIdsIntoNames()
    {
        Check.Equal("Unleash", LogReplay.Pretty("UNLEASH"), "plain");
        Check.Equal("Wild Strike", LogReplay.Pretty("INTOTHESPIREVERSE-WILD_STRIKE"), "modded prefix dropped");
    }

    [Test]
    public static void RunHistoryReadsDecksDefenseAndResult()
    {
        const string json = """
        {
          "win": true, "start_time": 1789137571, "run_time": 4899, "ascension": 6, "seed": "3YKUYH5798ZF",
          "map_point_history": [
            [ { "map_point_type": "ancient", "player_stats": [ { "player_id": 11, "damage_taken": 0, "hp_healed": 65 } ] },
              { "map_point_type": "monster", "player_stats": [ { "player_id": 11, "damage_taken": 7, "hp_healed": 3 } ] } ],
            [ { "map_point_type": "boss", "player_stats": [ { "player_id": 11, "damage_taken": 5, "hp_healed": 0 } ] } ]
          ],
          "players": [ { "id": 11, "character": "CHARACTER.THETAILOR-THE_TAILOR",
                         "deck": [ { "id": "CARD.STRIKE_TAILOR" }, { "id": "CARD.THETAILOR-SCRAP", "current_upgrade_level": 1 } ] } ]
        }
        """;
        RunHistory h = RunHistory.Parse(json);
        Check.True(h.Win, "win");
        Check.Equal(3, h.Floors, "floors across acts");
        Check.Equal(1789137571L, h.StartTime, "start");
        Check.Equal(4899L, h.RunTime, "run time");
        Check.Equal(6, h.Ascension, "ascension");
        Check.Equal("3YKUYH5798ZF", h.Seed, "seed");
        Check.Equal("monster", h.Rooms![2], "room by floor");
        Check.Equal("boss", h.Rooms![3], "floors count on across acts");
        RunHistory.PlayerRecord p = h.Players.Single();
        Check.Equal("CHARACTER.THETAILOR-THE_TAILOR", p.CharacterId, "character");
        Check.Equal(12, p.Taken, "damage taken");
        Check.Equal(3, p.Healed, "healed, starting HP on the first point excluded");
        Check.Equal("CARD.THETAILOR-SCRAP:1", $"{p.Deck[1].CardId}:{p.Deck[1].Upgrades}", "upgrades");
    }

    [Test]
    public static void ReplayReadsTheSupportLinesItWrites()
    {
        string[] log =
        {
            "Who Carried v1.2.0 - run SEED2:1 started 2026-09-23 20:00",
            "player 11 = Moth (The Tailor) #5c350f",
            "player 22 = Ironside (The Necrobinder) #ee82ee",
            "[F3 A1] fight start: Toadpoles",
            "[F3 A1] " + LogReplay.SupportLine("Moth", "Ironside", SupportKind.Energy, 2, "BELIEVE_IN_YOU"),
            "[F3 A1] " + LogReplay.SupportLine("Moth", "Ironside", SupportKind.Block, 8, "RALLY"),
            "[F3 A1] " + LogReplay.SupportLine("Moth", "Ironside", SupportKind.Draws, 1, "HUDDLE_UP"),
            "[F3 A1] " + LogReplay.SupportLine("Ironside", "Moth", SupportKind.Cards, 3, "GLIMPSE_BEYOND"),
            "[F3 A1] " + LogReplay.SupportLine("Ironside", "Moth", SupportKind.Buffs, 2, "BLAZE"),
            "[F3 A1] " + LogReplay.SupportLine("Stranger", "Moth", SupportKind.Energy, 5, "?"),
            "[F3 A1] support: no giver for 1 energy to Moth | ?",
            "[F3 A1] fight end, saved",
        };
        Check.Equal("Moth gave 2 energy to Ironside | BELIEVE_IN_YOU",
            LogReplay.SupportLine("Moth", "Ironside", SupportKind.Energy, 2, "BELIEVE_IN_YOU"), "line format");

        LogReplay.Result r = LogReplay.Parse(log);
        PlayerTotals moth = r.Stats.Get(11)!, ironside = r.Stats.Get(22)!;
        Check.Equal(2, moth.EnergyGiven, "energy; an unknown giver and a no-giver line add nothing");
        Check.Equal(8, moth.BlockGiven, "block");
        Check.Equal(1, moth.CardsDrawnForTeam, "draws");
        Check.Equal(3, ironside.CardsGiven, "cards");
        Check.Equal(2, ironside.BuffsGiven, "buffs");
        Check.Equal(0, ironside.EnergyGiven, "receiving isn't giving");
    }

    [Test]
    public static void ABuffBonusReplaysAsBuffBonusNotDebuffBonus()
    {
        var strength = new SourceRef(SourceKind.Power, "STRENGTH_POWER", "Strength");
        string line = LogReplay.BuffBonusLine("Ash", strength, 4, "Moth", "+3 Strength, x1, 13 hp");
        Check.Equal("Ash +4 buff bonus via STRENGTH_POWER (Strength) on Moth's hit (+3 Strength, x1, 13 hp)", line, "line");
        string[] log = { "player 1 = Ash (The Regent) #d85a30", "[F3 A1] fight start: Cultist", "[F3 A1] " + line };
        PlayerTotals ash = LogReplay.Parse(log).Stats.Get(1)!;
        Check.Equal(4, ash.BuffBonus["Power:STRENGTH_POWER"].Amount, "buff bonus");
        Check.Equal(0, ash.DebuffBonus.Count, "not a debuff bonus");
    }

    [Test]
    public static void TheBonusDamageSumIsNotSaved()
    {
        var s = new RunStats();
        s.RecordBuffBonus(1, new SourceRef(SourceKind.Power, "STRENGTH_POWER", "Strength"), 4);
        string json = System.Text.Json.JsonSerializer.Serialize(s, WhoCarriedJson.Default.RunStats);
        Check.True(!json.Contains("BonusDamage"), "a computed sum isn't written into stats.dat");
        Check.True(json.Contains("BuffBonus"), "the buff bonus itself is");
    }

    [Test]
    public static void ReplayReadsTakeBacks()
    {
        var weak = new SourceRef(SourceKind.Power, "WEAK_POWER", "Weak");
        string[] log =
        {
            "player 1 = Ash (The Regent) #d85a30",
            "player 2 = Moth (The Silent) #7fff00",
            "[F3 A1] fight start: Cultist",
            "[F3 A1] Ash prevented 4 via WEAK_POWER (Weak) | CULTIST hit Moth for 6 (x0.75, block 0)",
            "[F3 A1] Ash took back 1 via WEAK_POWER (Weak) | CULTIST hit Moth for 6, credited earlier this turn",
            "[F3 A1] " + LogReplay.SupportLine("Ash", "Moth", SupportKind.Protection, 5, "GUARDED_POWER"),
            "[F3 A1] " + LogReplay.TakeBackLine("Ash", "Moth", SupportKind.Protection, 2, "GUARDED_POWER"),
        };
        Check.Equal("Ash took back 2 protection from Moth | GUARDED_POWER",
            LogReplay.TakeBackLine("Ash", "Moth", SupportKind.Protection, 2, "GUARDED_POWER"), "line");
        PlayerTotals replayed = LogReplay.Parse(log).Stats.Get(1)!;
        Check.Equal(3, replayed.DebuffPrevented[weak.Key].Amount, "prevented, less what was taken back");
        Check.Equal(3, replayed.DamagePreventedForTeam, "protection, less what was taken back");

        var live = new RunStats();
        live.RecordDebuffPrevented(1, weak, 4);
        live.TakeBackDebuffPrevented(1, weak, 1);
        live.RecordSupport(1, 2, SupportKind.Protection, 5);
        live.TakeBackSupport(1, 2, SupportKind.Protection, 2);
        Check.Equal(live.Get(1)!.DebuffPrevented[weak.Key].Amount, replayed.DebuffPrevented[weak.Key].Amount, "same as live");
        Check.Equal(live.Get(1)!.DamagePreventedForTeam, replayed.DamagePreventedForTeam, "same as live");
    }
}
