# 5. Awards and the game's badges

- Status: Accepted
- Date: 2026-11-21

## Context

The recap gives its own awards so support players get credit a damage ranking can't give them, and it also shows the badges the game hands out.

## Decision

Each award goes to the one player who leads it, ties to the higher-ranked player, with minimums so one stray gift doesn't win a title. Award order decides each player's headline. Badges are asked of the game directly when the run ends.

## Consequences

Solo runs only get the awards that don't compare players. Clutch ignores floors where the player went down.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class AwardBuilder`** (`src/WhoCarried/Core/AwardBuilder.cs`)

  Broadcast-style superlatives, so support players get credit a damage ranking can't give them. Each award goes to the one player who leads it (ties: the higher-ranked player); awards nobody has earned are left out. In solo runs only the awards that don't compare players are given.

- **`public const int MinEnergyGiven = 2, MinCardsGiven = 3, MinBlockGiven = 10, MinBuffsGiven = 3, MinDrawsGive...`** (`src/WhoCarried/Core/AwardBuilder.cs`)

  What a support award needs, so one stray gift doesn't win a title.

- **`PlayerInfo? hitter = Most(byRank, p => T(p)?.BiggestHit ?? 0);`** (`src/WhoCarried/Core/AwardBuilder.cs`)

  In this order: a player's first award is their headline on the scoreboard, so the more telling ones lead.

- **`foreach ((string title, SupportKind kind, int min, string detail) in SupportAwards)`** (`src/WhoCarried/Core/AwardBuilder.cs`)

  Help given straight to teammates, one award per kind. Before Wall, so a support player's headline is this.

- **`if (byRank.All(p => defense.ContainsKey(p.NetId)) && byRank.Select(p => defense[p.NetId].Taken).Distinct()....`** (`src/WhoCarried/Core/AwardBuilder.cs`)

  Damage taken comes from the game's own per-floor history; only compare when every player has it.

- **`private static Dictionary<ulong, int> FightsLed(RunStats stats, IReadOnlyList<PlayerInfo> players)`** (`src/WhoCarried/Core/AwardBuilder.cs`)

  How many fights each player out-damaged everyone else in (a tie at the top counts for nobody).

- **`public sealed class FloorLows`** (`src/WhoCarried/Core/FloorLows.cs`)

  Each player's lowest end-of-floor HP (as a share of max HP) from the game's per-floor history, for "Clutch". Floors where the damage taken used up all the HP they came in with are skipped: they went down there, and a co-op revive afterwards isn't a close call.

- **`private static void CommitFightLows()`** (`src/WhoCarried/Game/Tracker.cs`)

  The fight is over: the lows of everyone still standing count. Used up once counted, since a won run commits the last fight's lows before that fight's own end comes.

- **`private static void RecordBadges(bool isVictory, SerializableRun? saved)`** (`src/WhoCarried/Game/Tracker.cs`)

  The same badges the game shows on its end screen and writes to its run history, for every player. Asked of the game directly, so they're there for guests in co-op too. Abandoned runs get none, as in the game.

