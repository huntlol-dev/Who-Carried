# Who Carried?

A Slay the Spire 2 mod that settles the argument at the end of every co-op run: who carried, and who was dead weight.

When a run ends, the recap opens over the victory or defeat screen and deals every player out as a card, ranked by damage, with awards for the things damage doesn't show. It can be opened mid-run too, with **F8** (rebindable) or the podium button on the game's top bar.

**[Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3802205096)** · pictures are on the Workshop page.

## What it shows

- **Scoreboard:** each player's damage, share of the team's damage, enemy block knocked off, and the bonus damage their Vulnerable and the Strength they gave set up for teammates. A skull on each portrait counts how many times that player died, the wipe that loses a run included. "The climb" stacks every fight of the run along the map.
- **Awards:** eighteen titles, one winner each (Heavy hitter, Enabler, Clutch, Protector, Battery, Care package, Bodyguard, Guardian, Medic, Coach, Playmaker, Wall, Siege breaker, Fight leader, Jack of all trades, Card factory, Unscathed, Punching bag), plus the game's own end-of-run badges.
- **Sources:** every card, relic, power, potion and orb that dealt damage, per player, plus HP a relic like Fur Coat cut without hitting, on its own line (not damage).
- **Debuffs:** who stacked what, the damage Weak and Strength-down kept off the team, and what enemy debuffs cost each player.
- **Support:** the energy, cards, block, buffs and draws each player gave their teammates, the damage their buffs kept off them and the HP they restored to them, then which cards they made for them (Souls included), each with a bar against the card they gave most.
- **Timeline:** damage per fight across the run.
- **Defense:** damage taken, blocked and healed, and how close anyone came to dying.
- **Decks:** everyone's final deck, with the damage each card dealt, and the gold each player earned over the run.
- **Run history:** the **Run history** button, right of Export, lists the last 100 runs by day and month: who played, the result, floor, ascension, team damage, and a crown on whoever dealt the most. Filter by Co-op or Solo, Victories or Defeats, and who you played with, and sort by start, floor, ascension or team damage. Pick a run to see its damage ranking, and open its recap, decks included; **Back to latest run** returns. The hotkey with no run loaded (the main menu, say) opens it too. With a controller, X on the recap opens it and View goes back to the latest run; on the page you choose, open, go back and step through the filters.

**Copy to clipboard** puts a picture of the scoreboard on the clipboard, ready to paste into Discord: everyone's card, their top sources and gold earned, and what they gave their teammates. **Export as image** renders the whole run as one tall summary card and puts it in the player's Steam screenshots.

## Good to know

- **Client side.** Only one player needs it. The manifest sets `affects_gameplay: false`, so the game doesn't compare it between co-op players, and the mod only reads game state: it never runs game commands, so it can't desync a run.
- **Modded content.** Nothing is hard-coded per character. Damage is read where the game applies it, so modded characters, cards, powers and summons are credited like vanilla ones. Tested with 10+ custom characters, 5-player lobbies and an extra-act mod.
- **Fair credit.** Shared Poison and Doom are split by each player's part of the pile, tick by tick. Vulnerable, Weak and Strength-down are credited to whoever applied them, and exact ties take turns. Hits on an enemy whose health bar shows infinite (an undying phase) don't count.
- **Generated cards.** Soulbound's extra Souls credit the buff's applier and count as gifts when they go to a teammate. Existing saves retain their old totals; missing historical gift details and old attribution are not reconstructed.
- **Game versions.** One build runs on both the public branch (v0.107) and the beta (v0.111); `Game/GameCompat.cs` looks up the few game APIs that differ by name.
- **Controller** support: bumpers switch tabs, the d-pad moves around.
- **Hotkey:** open the recap and click the key on the top bar — the one reading **F8 toggles the recap** — then press the key you want. Esc cancels; Delete or Backspace clears it, leaving the podium button. The setting is saved in `settings.json` in the mod's data folder.
- **Experimental:** some modded effects deal damage with no dealer and no card (Hextech Runes' Burn), which shows as Unknown. `"experimentalEffectSources": true` in `settings.json` credits it to the effect that was running; restart the game after changing it.
- **Files** live in the game's save folder under `WhoCarried/` (`%APPDATA%\SlayTheSpire2\WhoCarried` on Windows). Each run has its own folder in `runs\`, named by when it started and its seed, holding its stats, its log (`events.log`), `run.json` (the mods, game build and players it was played with) and `summary.json` (decks, damage taken, healing, gold, floor, ascension and length, about 5 KB of text, so run history can show the run again). The last 100 runs are kept. Lines written before a run starts go to `mod.log`, fresh each launch.
- **Saves look gone?** They aren't deleted. The game keeps modded saves apart from vanilla ones, so progress seems to vanish the first time you play with any mod, not just this one. Vanilla saves are untouched and come back without mods. To bring them into your modded game, use [Import Vanilla Saves](https://steamcommunity.com/sharedfiles/filedetails/?id=3747503308).

### Steam Deck and Linux

The game's native Linux build doesn't let mods patch it yet, so run the Windows build through Proton:

1. Game Properties → Compatibility: force Proton 9.0.
2. Game Properties → General → Launch Options: `%command% --rendering-driver vulkan` (without it the screen stays black).

## Building from source

You need the .NET 9 SDK and a Slay the Spire 2 install; the build references the game's own DLLs, and there are no NuGet packages.

1. Copy `local.props.example` to `local.props` and set `GameDir` to your Slay the Spire 2 folder (in Steam: right-click the game → Manage → Browse local files).
2. Build: `dotnet build src/WhoCarried -c Release`
3. Test: `dotnet run --project tests/WhoCarried.Tests` (the tests cover `Core/`, which has no game dependencies). The code has no comments, and a test fails on new ones: decisions about the code are in [docs/adr](docs/adr/README.md).
4. Install into the game (close it first; it locks the DLL): `powershell -File tools/deploy.ps1`. This copies `WhoCarried.dll` and `WhoCarried.json` into `<game>/mods/WhoCarried/`.

To build against another game version's DLLs, pass `-p:GameData=<folder with sts2.dll>`.

## How it's put together

| Folder | What's in it |
|---|---|
| `src/WhoCarried/Core` | The stats, attribution rules, awards and view models. Plain C#, no game types, unit-tested. |
| `src/WhoCarried/Game` | Harmony patches on the game's hooks (damage, powers, block, combat start and end, run end) and the glue that turns game events into Core calls. |
| `src/WhoCarried/UI` | The recap panel, its eight views, the summary image, the top-bar button and controller input, built from the game's own fonts and art at runtime. |
| `tests/WhoCarried.Tests` | A small console test runner for Core. |
| `docs/design` | The specs and plans the mod was built from. |

### Developer checks

Two files in the mod's data folder switch on developer tools at start-up:

- `preview.flag` opens the recap with sample data about 10 s after the game loads, screenshots every view into the data folder, with the exported image and the Copy to clipboard picture (`preview-share.png`), then closes it. The file can hold a party size (`1`–`4`), or a comma-separated list of up to five character ids, like `IRONCLAD,IRONCLAD,REGENT`, to check players who share a character. Use `timer eng` or `timer zhs` to check that changing elapsed time leaves the recap's neighboring statistics in place; results are logged, with `preview-timer-normal.png` saved after ordinary ticks pass and `preview-timer.png` after the long-run and visibility checks pass. Use `copy` (or `copy zhs`) to check Copy to clipboard for real, on a sample whose first player has a long name. It saves the picture (`preview-copy-share.png`, and a mid-run one as `preview-share-midrun.png`), clicks the button with the recap closing straight after, then double-clicks it. It logs the clipboard's formats and the size read back from it, and saves `preview-copy.png` showing the button and status line, then `preview-copy-failed.png` with the failure message in the bar. It overwrites your clipboard.
- `replay.flag` rebuilds the recap of the run played most recently from its `events.log`, with the current rules. If the file holds a run's folder name (e.g. `2026-09-27_2140_TB20BJ6WUGJ2`), it rebuilds that run instead; a name that isn't there replays nothing and says so in `mod.log`.

## What's changed

[CHANGELOG.md](CHANGELOG.md) — what each release added, changed and fixed.
[docs/releasing.md](docs/releasing.md) — how a build reaches players, and what to check first.

## Credits

Made by huntlol-dev for a co-op group that couldn't stop arguing. Code written with help from AI (Claude Code); the design docs show how.

Simplified Chinese translation by [米拉克 (MerakW)](https://github.com/MerakW). German translation by [lamali292](https://github.com/lamali292).

Not affiliated with or endorsed by Mega Crit. Slay the Spire is a trademark of Mega Crit.

## License

[MIT](LICENSE)
