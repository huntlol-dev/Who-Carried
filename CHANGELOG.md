# Changelog

[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) format, [semver](https://semver.org/spec/v2.0.0.html) numbers.

## [Unreleased]

### Fixed

- **Damage from The Gambler's Chambered Round now counts.** That mod switches off two of the game's damage events for its Reflex cards. Who Carried never saw those hits, so they were missing from the player's damage and from enemy block knocked off. It also didn't credit teammates with the bonus damage their Vulnerable or Strength added. Each of those hits now counts once. This works for any mod that switches those events off the same way; without such a mod nothing changes. Runs already saved keep the numbers they had. Checked in a real three-act co-op run with The Gambler.

## [2.2.0] — 2026-11-30

### Added

- German, following the game's language. Contributed by lamali292 (#2).

### Fixed

- **Scoreboard card borders are smooth again.** The neon outlines were drawn without smoothing, so on the tilted cards they looked jagged and broke into dashes, most of all at lower resolutions. They now have soft edges, like the rest of the card.

- **Intangible, Buffer and Tungsten Rod no longer count as block.** When one of these cut a hit on a player, the HP it saved could be added to that player's Blocked number and count towards the Wall award. Now Blocked is only block, plus armour from mods that add it. Runs already saved keep the numbers they had. Checked in a real fight: Buffer stopped two hits and Blocked stayed 0.

- **Block and draws given through Guard Allies now count.** That mod lets you aim a Skill at a teammate, and for that play the game treats the card as theirs, so Who Carried saw them giving the block or draw to themselves and left it out. Credit now goes to the player who played and paid for the card. This works for any mod that lends a card to a teammate the same way; without such a mod nothing changes. Checked against the game's own cards on the current version and the beta; not yet tried in a real co-op game with Guard Allies.

- **Damage kept off is now worked out turn by turn, and no longer counts HP a player could not have lost.** Before, each hit was checked on its own, so a hit that would have killed a teammate was credited with all the HP they had, and so was the next one. Now each enemy turn starts from the player's real HP and block, and a debuff is only credited with HP the player really would have lost. When Weak, Strength loss and a teammate's protection cut the same hits, the HP they kept off together is shared evenly between them instead of going to nobody. Block gained on top of block still standing, and an enemy without a debuff that hits after one with it, are counted too. In near-death turns your numbers can go down, sometimes noticeably (for example when a teammate on low HP takes a multi-hit attack). Runs already saved keep the numbers they had. Checked against thousands of made-up fights and in a real solo fight; not yet tried in co-op.

## [2.1.0] — 2026-11-16

### Changed

- **Run history's list is tidier.** Everyone who played has the same size portrait in an evenly spaced slot, with yours first, marked "You". A crown marks whoever dealt the most damage; hover them for their share. The numbers line up, and the headings you can sort by have a clearer arrow. In a lobby of more than four, the top damage dealer is always shown.
- **Scoreboard cards take the shape of the game's cards, in neon.** The character picture now runs up behind the game's card ribbon, which closes its top, and its glowing outline in the player's colour has cut corners at the bottom, like the game's own cards. The stats box and the award tab get the same cut corners, and the name sits centred on the ribbon. The rank gem sits a little higher, so it no longer covers the picture's corner. The coloured bars beside some portraits are gone (the picture's edges stretch to fill its box), and the portrait is zoomed out a little so it looks less pixelated. Award cards and the exported and copied pictures get the same look.
- A card's "0 Block" is greyed out, so the numbers that happened stand out.

### Fixed

- **Damage kept off by debuffs was too low on multi-hit attacks.** When Weak, Strength loss (Dying Star, Piercing Wail) or a teammate's protection shrank an enemy's hits, each hit was checked against all of the player's block. The full-size hits would have used that block up, so the later ones would have hurt: two hits of 7 taken to 0 into 10 block now count 4 kept off, not 0.

### Removed

- The "Most damage" column, and sorting the list by it. The crown and the side panel show the same thing.

## [2.0.0] — 2026-11-14

### Added

- **Run history**, a button on the recap right of Export. It lists your last 100 runs, grouped by day and month, with who played, the result, floor, ascension, team damage and who dealt the most. Filter by Co-op or Solo, Victories or Defeats, and who you played with; sort by when it started, floor, ascension, team damage or the biggest carry. Pick a run to see its damage ranking, then open its recap, decks included. An older run's recap has its date in the title and a **Back to latest run** button. It works with a controller too: X on the recap opens it, View goes back to the latest run, and on the page you choose, open, go back and step through the filters. In controller mode the recap hides Copy to clipboard, which has no pad button, and button pictures no longer make a stone taller. In Simplified Chinese too.
- Pressing the hotkey when no run is loaded, like on the main menu, now opens the run history.
- Each run now also saves a small `summary.json` (decks, damage taken, healing, gold, floor, ascension and length; about 5 KB, text only). Runs from before this update are listed too, and their decks come from the game's own saved run if it still has it.

## [1.4.1] — 2026-11-13

### Fixed

- Works with Slay the Spire 2's v0.113 beta (the Fool) as well as the current public version. On the beta, 1.4.0 didn't record how a run ended: no victory or defeat, no badges, and the run was never marked as finished.
- On the beta, damage soaked after Osty took his share went uncounted, and kills that don't come from a hit, like Doom's, weren't credited.
- The podium's tooltip in the top bar uses the game's style again on the beta.
- The Fool's Wuppy counts like Osty: hits it soaks go to its owner's Defense.

## [1.4.0] — 2026-11-09

### Added

- **Damage prevented** in Support: damage your buffs kept off teammates, like Intercept (they take nothing from attacks) and Tank (they take half), with a new award, **Guardian**.
- **Healing** in Support: HP you restored to teammates, like a Blood Potion thrown at them or Regen you gave them, in or out of a fight, with a new award, **Medic**.
- Strength you give a teammate (Blaze, Coordinate, a Strength or Flex Potion thrown at them, Mazaleth's Gift) now counts the extra damage it adds to their attacks as your **bonus damage**, like your Vulnerable does, and for **Enabler**.

## [1.3.1] — 2026-11-01

### Fixed

- A run you leave and come back to keeps everything it counted, however many runs you play in between. Starting a singleplayer run in the middle of a co-op run used to wipe the co-op run's first part. Each run now has its own folder in `WhoCarried\runs\`, and the last 100 runs are kept. Your last two runs are moved there the first time the game starts with this version.

## [1.3.0] — 2026-09-27

### Added

- Deaths on each player's scoreboard card and in the exported image: a skull on their portrait counts how many times they died, the wipe that loses a run included. Winning or abandoning a run doesn't add one, and deaths from before this update can't be recovered.
- Gold earned per player in the Decks tab and the exported image, from the game's own run history, so it's there for co-op guests and reloaded runs too.
- **Copy to clipboard**, beside Export as image on the recap: one click puts a picture of the run on the clipboard, ready to paste into Discord. It's the scoreboard without the recap's buttons, with each player's gold earned and what they gave their teammates. Tried on Windows; Steam Deck (Desktop Mode) and Mac haven't been tried yet.
- **Cards given** in Support and the exported image: which cards each player made for their teammates, Souls included, each with a bar against the card they gave most.
- The Sources tab notes HP a player's relic cut from enemies without hitting them, like **Fur Coat** starting enemies at 1 HP. It's shown on its own line and isn't counted as damage.

### Changed

- The Esc key beside Close on the recap's top bar can be clicked to close it, and lights gold on hover like the hotkey's key.
- The damage number on every scoreboard card sits at the same height, whether or not the player has bonus damage. It's a little smaller, with room above it.
- Export as image moves to a plain stone beside Copy to clipboard, which takes the bronze one.
- Long messages on the recap's top bar wrap onto a second line instead of running under Escape and Close.
- Every award has a picture of its own, from the game's icons, and so do the Given to teammates (a high five), Defense, Climb and Debuffs headings. A picture no longer stands for two things on the same page: Wall, Siege breaker and Bodyguard all used to be the shield.

### Fixed

- Vantom, Inklets and Skulking Colony no longer hand out fake "block knocked off": their HP caps (Slippery, Hardened Shell) were counted as enemy block, which could decide Siege breaker.
- Debilitate gets credit for the extra Vulnerable damage and Weak protection it adds, instead of whoever applied the Vulnerable or Weak. Paper Phrog, Cruelty and Paper Krane's extra no longer goes to the debuff's applier either.
- Block that Expose strips from an enemy counts as block knocked off.
- Hitting an enemy that can't die right now no longer counts as damage. The Waterfall Giant's last turn after it's beaten, and modded enemies with the same kind of undying phase, show an infinite health bar; attacks into them used to pad the attacker's damage and block knocked off. The blow that knocks the Giant down still counts, and so does everything done against its final attack. Runs recorded before this update keep their old totals.
- Who Carried no longer changes how other mods' effects play when they're built on one shared generic class. Since 1.2.0, watching them could make every version of that class run as the same one: several "auto-play your Form card at the start of combat" runes each looked for the same card, so all but one did nothing, and in co-op the first turn could desync. Hooks in generic classes are no longer watched; their damage just isn't credited to them.
- Soulbound-generated Souls credit the power's applier instead of its recipient. New creation events preserve that credit during replay; historical saves are not retroactively corrected.
- Tall exported summaries retain their lower sections instead of being cut off at 8192 pixels.
- The recap's timer no longer nudges the statistics beside it as it ticks.
- In Chinese, the damage number on a scoreboard card no longer spills over the top of its box.

## [1.2.0] — 2026-09-24

### Added

- Simplified Chinese, following the game's language. Contributed by MerakW (#1).
- **Support** tab: the energy, cards, block, buffs and draws players gave teammates, also on the exported image. Five awards go with it: **Battery**, **Care package**, **Bodyguard**, **Coach** and **Playmaker**.
- Defense: damage a pet takes for its owner shows as **tanked by pets**.
- Players on the same character get lighter shades of its colour, so they can be told apart.
- Fairer credit for modded effects: extra armour layers count as block, outright kills count as the effect's damage, and debuff stacks that turn into another debuff keep whoever applied them.
- Experimental, off by default: `"experimentalEffectSources": true` in `settings.json` credits modded damage with no dealer to the effect that dealt it, instead of Unknown.

### Changed

- The scoreboard cards show more of each character's portrait.

### Fixed

- Co-op guests no longer lose earlier fights when the host reloads the run.
- Strength-down gets credit for an enemy attack it takes to 0.
- Changing the hotkey no longer resets the rest of `settings.json`.
- Logs show the mod's real version, not `v0.1.0`.

## [1.1.0] — 2026-09-17

### Added

- Rebindable hotkey: click the key on the recap's top bar and press the one you want. Esc cancels, Delete clears. Saved in `settings.json`; still F8 by default.

### Changed

- The recap's controls are drawn by the mod now, not borrowed from the reward screen.
- **Save image** is **Export as image**, and has moved from the top-right corner to beside the tabs.
- The hotkey is a key cap in the top bar; **Close** is a word wearing the game's cancel key.

### Fixed

- Opening the recap no longer risks clicking **Save image** underneath it.
- *Saved to your Steam screenshots* no longer runs under the Close button.
- Buttons keep their shape at every width, and an icon no longer stretches one taller.
- The controller's confirm glyph appears on the export button.

## [1.0.0] — 2026-09-15

First Workshop release: the co-op recap in seven views, live while you play; the podium button and F8; Save image to Steam screenshots; controller support; Poison and Doom split by share of the pile.
