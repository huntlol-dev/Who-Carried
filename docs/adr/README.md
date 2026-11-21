# Architecture decision records

Decisions about the code that the code can't say for itself. The code has no comments ([ADR 1](0001-no-code-comments.md)), so this is where the reasons live. When a change alters a decision, update its ADR in the same commit.

| ADR | About |
|---|---|
| [1. No comments in the code](0001-no-code-comments.md) | The rule, the ratchet test, and the audit that moved the comments here |
| [2. Who gets credit](0002-who-gets-credit.md) | Precedence of facts for hits, debuffs, kills, gifts; nobody rather than a guess |
| [3. How damage is measured](0003-how-damage-is-measured.md) | Bonus damage, damage kept off per turn, shared piles, absorb layers, heals |
| [4. What the numbers mean](0004-what-the-numbers-mean.md) | Damage dealt is HP removed; what sits beside it and is never added |
| [5. Awards](0005-awards.md) | Award rules, minimums, headline order, the game's badges |
| [6. Game compatibility](0006-game-compatibility.md) | One build for several game versions, and next to other mods |
| [7. Never break the game](0007-never-break-the-game.md) | Nothing throws into the game; failures degrade and are logged |
| [8. Pure Core and game glue](0008-pure-core-and-game-glue.md) | Core has no game types; Game/ is glue; per-fight memory |
| [9. Run files](0009-run-files.md) | One folder per run, matching resumed and co-op runs, old layouts |
| [10. Run history](0010-run-history.md) | Background reads, the live run from memory, nothing moves |
| [11. The recap's look](0011-recap-look.md) | One picture, one meaning; owner-reviewed visual choices |
| [12. Godot UI rules](0012-godot-ui-rules.md) | Layout timing, substitute fonts, signals, mouse filters |
| [13. Controller input](0013-controller-input.md) | Focus, bindings, nothing leaking to the game |
| [14. Copy, export, screenshots](0014-copy-export-and-screenshots.md) | Clipboard per OS, Steam screenshots, status messages |
| [15. Language](0015-language.md) | Chinese kept complete, lazy tables, unbroken names |
| [16. Dev preview and replay](0016-dev-preview-and-replay.md) | The flag-driven visual checks |
| [17. Credit referee](0017-credit-referee.md) | The simulator that checks damage kept off |
| [18. Building](0018-building.md) | local.props, the version in the manifest |
