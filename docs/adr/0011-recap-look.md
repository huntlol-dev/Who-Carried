# 11. The look of the recap

- Status: Accepted
- Date: 2026-11-21

## Context

The recap borrows the game's art and card shape, but it must stay readable, give each picture one meaning, and not move text when parts are added.

## Decision

One picture means one thing on a page. Additions to a card go on the portrait, not the text box. The mod draws its own button stone and icons in hard pixels rather than loading game textures that can move.

## Consequences

Choices the owner reviewed (a straight podium, Copy as the main action, Close as a word) are recorded below.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static class Dib`** (`src/WhoCarried/Core/Dib.cs`) · also a comment in the code

  A device-independent bitmap, Windows' `CF_DIB` clipboard format, from RGBA pixels: a 40-byte BITMAPINFOHEADER, then 32-bit pixels in blue, green, red, alpha order, bottom row first. Alpha is always 255: the picture is opaque, and apps disagree about what a DIB's fourth byte means.

- **`public static class HardPixels`** (`src/WhoCarried/Core/HardPixels.cs`)

  Hard-edged pixel art from a big smooth render: each block of pixels becomes the one colour that covers most of it. Unlike averaging, it never blends two colours into a new one, so edges come out stepped like hand-placed pixels.

- **`public static class HewnStoneArt`** (`src/WhoCarried/Core/HewnStoneArt.cs`)

  The recap's own button stone, drawn rather than loaded from the game: a slab with its corners chamfered away, a bronze rim lit along the top and shadowed along the bottom, and a bevel just inside it. Whole pixels only, so the edges step like the game's hand-drawn art (the same reason `HardPixels` exists).

The tile is square and nine-sliceable: the `Result.Margin` corners hold their shape while the middle stretches, so one texture dresses a button at any width. That is the defect this replaces — the old stone scaled whole, so the same art came out a different shape on a wide button than on a narrow one.

- **`public static class PlayerShades`** (`src/WhoCarried/Core/PlayerShades.cs`)

  Players who share a colour (two Ironclads) get gentle shades of it, so they can be told apart. The first in join order keeps the true colour; each later one takes the smallest change of lightness, and a small hue nudge away from the run's other colours, that makes it clearly different from everyone. Nothing here names a character or a colour.

- **`public static class TopBarIconArt`** (`src/WhoCarried/Core/TopBarIconArt.cs`)

  The top-bar button's icon. Its SVG canvas is `Width`×`Height` units, one unit per screen pixel at 1080p (the Map icon's box). The game's SVG renderer draws it at `RenderScale`, and every `Block`×`Block` block becomes one hard pixel: art at `ArtScale`× with stepped edges, like the game's own icons (the Map's art is 114×104), which the game then shrinks the same way.

- **`public const float NudgeLeft = 8f;`** (`src/WhoCarried/Core/TopBarIconArt.cs`)

  How far left of centre the icon sits in its slot. The bar's ragged bottom edge has a spike reaching up to y 64.5 at x 1653–1660 (1920-wide screens), right under the podium's bottom-right corner at 1656; 8 clears it by about 5, and still clears it when the icon grows on hover.

- **`public const float HoverGrow = 1.1f, HoverBright = 1.1f, PressDim = 0.4f, SettleSeconds = 1f;`** (`src/WhoCarried/Core/TopBarIconArt.cs`)

  Hover and press, as the game's top-bar buttons do them (no tilt: the owner wants it straight).

- **`_tally = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };`** (`src/WhoCarried/UI/CardFace.cs`)

  A small count on the picture's lower-left corner (a player's deaths). The left, because in a fanned hand the next card covers each card's right side; above the plaque's row, so a long award can't run into it.

- **`internal static class HewnStone`** (`src/WhoCarried/UI/HewnStone.cs`)

  The recap's controls. The one action worth pressing gets a stone this mod draws (`HewnStoneArt`), nine-sliced so it holds its shape at any width; the keys the bar names get caps; everything else is a painted word. Nothing here loads a texture from the game, so nothing here can break when the game moves its art.

- **`internal static class HistoryMarks`** (`src/WhoCarried/UI/HistoryMarks.cs`)

  The run history page's drawn marks: the sort arrows, a group's chevron and the crown. Shapes, not font glyphs, so their size and weight are ours. Points are in mockup px on the box named beside each shape.

- **`public static Control Crown(Kit k)`** (`src/WhoCarried/UI/HistoryMarks.cs`)

  Gold with a dark edge. It means one thing: this player dealt the most damage in the run.

- **`public static Control Portrait(Kit k, RunPlayer player, bool hasInfo, float size, Action<Control, string, s...`** (`src/WhoCarried/UI/HistoryRows.cs`)

  A player's character in a coin ringed with their colour. A character whose mod is off is a grey-ringed "?"; a character that wasn't saved is a blank grey-ringed coin. Each of those two means one thing only.

- **`Button copy = HewnStone.Slab(k, Loc.Text("WHO_CARRIED.action.copy_image"), HewnStone.SlabHeight);`** (`src/WhoCarried/UI/RecapPanel.cs`)

  Copy to clipboard is the main action, on the bronze stone; Export as image sits beside it on the plain one.

- **`HBoxContainer closing = Closing(k, hints, Loc.Text("WHO_CARRIED.action.close"), onClose);`** (`src/WhoCarried/UI/RecapPanel.cs`)

  Close is a word, not a stone: it is the one control nobody hunts for, and the key beside it already does the job. The cap and the glyph are the same hint for two devices — PadHints shows exactly one of them. The cap is a button like the hotkey's: clicking it closes too, since that is what it reads as.

- **`public static Texture2D? AwardArt(Kit k, Award award) => AwardArt(k, award.Title);`** (`src/WhoCarried/UI/RecapTexts.cs`)

  The picture for each of the recap's own awards, from the game's icons. Each award has its own, and none is a heading's or a Support card's, so a picture never stands for two things on the same page. Enabler, Protector and Clutch share theirs with the debuffs and the HP they're for.

- **`public static readonly Color TallyEdge = new("9a9486");`** (`src/WhoCarried/UI/RecapTheme.cs`)

  A card's corner count (deaths): muted, so it doesn't read as a second award.

- **`body.AddChild(Pad(_number.Control, em * 0.6f));`** (`src/WhoCarried/UI/ScoreboardTab.cs`)

  Room above the number: the lines below carry their font's space under the text, so a centred block sits high.

- **`Face.SetTally(GameArt.Get(GameArt.Skull), row.Deaths > 0 ? Kit.Num(row.Deaths) : "");`** (`src/WhoCarried/UI/ScoreboardTab.cs`)

  Deaths as a skull and a count on the picture, so the text box below stays the same with or without them.

- **`bool none = row.BlockRemoved == 0;`** (`src/WhoCarried/UI/ScoreboardTab.cs`)

  No block knocked off: greyed, so the eye goes to the numbers that happened. It keeps its place.

- **`private static void Hold(Control line, bool shown) => line.Modulate = shown ? Colors.White : Colors.Transpa...`** (`src/WhoCarried/UI/ScoreboardTab.cs`)

  Shows or hides a line but keeps its room, so every card's number sits at the same height.

- **`int last = fights - 1;`** (`src/WhoCarried/UI/TimelineTab.cs`)

  Each line ends in its player's name, so lines of close colours can still be told apart.

- **`internal static class TopBarButton`** (`src/WhoCarried/UI/TopBarButton.cs`)

  The podium button in the game's top bar, just left of the Map button: click to open the recap (or reach it with the controller's top-bar navigation and press A), hover or select it for the game's tooltip. It grows and brightens like the game's own top-bar buttons, but stays straight.

- **`string[] banned = { "text", "image", "filter", "use" };`** (`tests/WhoCarried.Tests/TopBarIconArtTests.cs`)

  Text needs fonts the game's SVG renderer doesn't have; images would mean embedded art; filters don't render.

