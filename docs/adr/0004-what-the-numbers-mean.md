# 4. What each number in the recap means

- Status: Accepted
- Date: 2026-11-21

## Context

Several numbers sound alike (damage dealt, block knocked off, bonus damage, HP cut, pet tanking, support) and players read them side by side.

## Decision

Damage dealt is HP removed. Block knocked off, bonus damage set up for teammates, HP cut without a hit, and pets' tanking are shown beside it and never added to it. Support only counts help given to a teammate, never to yourself.

## Consequences

Totals never count the same HP twice, and each number has one meaning wherever it appears.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`Dictionary<ulong, int> dealt = players.ToDictionary(p => p.NetId, p => stats.Get(p.NetId)?.DamageDealt ?? 0);`** (`src/WhoCarried/Core/RecapBuilder.cs`)

  "Damage dealt" everywhere is HP removed; block knocked off is its own smaller number.

- **`private static IReadOnlyList<GivenCard> GivenCards(PlayerTotals? totals) => totals == null`** (`src/WhoCarried/Core/RecapBuilder.cs`)

  What a player made for their teammates, most first. Cards they made for themselves aren't support, and runs saved before gifts were recorded card by card have none to list, though their Cards support total stays.

- **`public int PetTanked { get; set; }`** (`src/WhoCarried/Core/RunStats.cs`)

  HP this player's pets (Osty) lost to enemies: hits they soaked, for their owner or on their own. Not part of the owner's damage taken, which is only the owner's own HP.

- **`public Dictionary<string, SourceTotal> DebuffBonus { get; set; } = new();`** (`src/WhoCarried/Core/RunStats.cs`)

  Extra damage teammates dealt because of damage-boosting debuffs (Vulnerable) this player applied, by power. Already inside the teammates' own damage; shown alongside, never added to team totals.

- **`public Dictionary<string, SourceTotal> BuffBonus { get; set; } = new();`** (`src/WhoCarried/Core/RunStats.cs`)

  Extra damage teammates dealt because of buffs this player gave them (Strength), by power. Already inside the teammates' own damage; shown alongside, never added to team totals.

- **`public int Deaths { get; set; }`** (`src/WhoCarried/Core/RunStats.cs`)

  Times this player died, the wipe that loses a run included. The kills the game does to end a run that's already over (after a win, or when abandoning) aren't deaths.

- **`public void RecordSupport(ulong giver, ulong recipient, SupportKind kind, int amount)`** (`src/WhoCarried/Core/RunStats.cs`)

  Something `giver` gave a teammate. Help a player gives themselves isn't support, so it's ignored.

- **`public static class StrengthGift`** (`src/WhoCarried/Core/StrengthGift.cs`)

  Strength one player gave another, and the HP it added to their attacks: bonus damage for the giver, like the extra damage their Vulnerable sets up. Pure arithmetic; the game layer keeps the ledger.

- **`if (target.Player == null && dealer is { IsEnemy: true } && facts.HpRemoved > 0)`** (`src/WhoCarried/Game/Tracker.cs`)

  A pet (Osty) taking an enemy's hit, often in its owner's place: its own result, HP it lost (block and any overkill onto the owner come in the owner's result).

- **`public static void OnPlayerDied(Player player)`** (`src/WhoCarried/Game/Tracker.cs`)

  A player died: a real death, not one something like Fairy in a Bottle stopped. Counted straight away, the wipe that loses a run included. To end a run that's over, the game kills every player: after the Architect win, which has already reported the run's end, and when abandoning, which is marked first. Those aren't deaths.

- **`Label cut = k.Text("", 14, RecapTheme.Muted);`** (`src/WhoCarried/UI/SourcesTab.cs`)

  HP the player's effects cut without hitting (Fur Coat): its own line, never damage.

