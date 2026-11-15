# Card picture frame

Short design, 2026-11-15. Planned for 2.1.0.

## Why

On the scoreboard cards the character picture was a bare rectangle: square corners, a hard lower edge, flat colour
bars beside a zoomed-out portrait, and the name ribbon lying across its top. The owner called it "very rough". The
game's ancient card frame has no picture window of its own (its inside is see-through), so nothing framed it.

## What was decided

Chosen by the owner from mockups drawn over a screenshot of a real 3-player run:

- **Outline.** A rounded line in the card's colour around the picture, like the text box's outline. Picked over a
  dark inset rim (too quiet on a dark card) and a soft fade (not a border).
- **A whole box under the ribbon.** All four sides and corners show; the ribbon and name sit above it, not across it.
  The picture keeps about its old height and moves down, which also closes the dead band above the text box. This
  replaced an earlier idea of making the picture taller.
- **Lined up with the text box.** The picture was a little wider than the box below it on the right.
- **No colour bars.** The strips beside a zoomed-out portrait are filled with the picture itself.
- **"0 Block" greyed.** Text and icon dim when nothing was knocked off; the chip keeps its place and outline.
- **Name centred on the ribbon.** It sat low, its shadow nearly touching the picture box; raised 0.25 em.
- **Portrait zoomed out from 0.8 to 0.575** (halfway to 0.35, which the owner found too far out). The select-screen
  picture is only 132×195 px, so at 0.8 it was blown up about 2.6× on a 1440p screen and looked pixelated; at 0.575
  it is about 2.2×. Further out, the stretched edges smear visibly. Sharper art would need a bigger source, which the
  game has only for its base characters (epoch portraits, win pictures); not pursued.
- **Rank gem clears the picture's corner.** Its tip landed on the box's rounded top-left corner and hid it, which
  read as a near-miss; it moved 0.3 em left and 0.5 em up. The hand drops a little to keep the higher gem off the
  tabs (about 12 design px for one or two players), checked in the solo and 2-player previews.

Not changed: banner, gem, the number and its lines, badges, and which band of the portrait shows.

## Approaches for the strips

1. **Stretch the picture's outer parts** (built). The middle stays exactly where it was; the stretch grows evenly from
   none to its most at the edge, so there is no seam and nothing is cropped. `PictureFit.Spread`, unit tested.
2. A blurred, stretched copy behind the picture with feathered edges (what the mockup showed). Needs a blur pass and
   ghosts where the two copies disagree.
3. Zoom to fill. Simplest, but crops more of the face, which the 0.8 zoom was chosen to avoid.

Claude's call, to be judged on the preview capture.

## How

- `CardFace`: the window's place is four constants (`PicX`, `PicY`, `PicW`, `PicH`); the plaque and the deaths count
  hang from its lower edge (`PicHook`). The outline is a panel drawn over the frame. Award cards share the window.
- `Kit.Rounded`: a small shader that rounds what a control draws, since the frame is see-through and corners can't
  be masked with the card's colour.
- `Kit.Cover` draws the pieces from `PictureFit.Spread`. `GameArt.EdgeColours` is gone.
- `ScoreboardTab.PlayerCard.Update` greys the block chip at zero.

## At release

The Workshop gallery's scoreboard pictures show the old cards; retake them.

## Second pass: the game card's shapes, in neon (same day)

The owner showed the game's own cards (Attack, Skill, Power) and asked whether the scoreboard card could look like
them. Mockups from the game's real card parts (pulled out with a temporary preview option, tinted) showed a dark
and a bright version of the game frame; the owner kept the neon look but wanted the game card's shapes. Chosen
from a further mockup:

- **Neon lines, the game card's shapes.** The card keeps its dark body and glowing lines in the player's colour, now
  drawn by the mod (`Kit.Neon`, Line2D strokes with two fainter, wider ones for the glow) instead of the ancient
  frame texture. The outer edge stays rounded; the stats box and the award tab have their corners cut at 45°
  (`Kit.CutBox`, StyleBoxFlat `CornerDetail = 1` for the tab), 0.8 em along each edge.
- **The banner is the picture's top.** As on the game's cards, the picture runs up behind the ribbon and its outline
  is only the sides and the cut bottom corners (`Kit.Cut` clips the picture). This reverses the first pass's "whole
  box under the ribbon": that complaint was about a ribbon lying across a closed box's top line, which no longer exists.
- **The game's card ribbon** (`card_banner`) replaces the ancient one, recoloured by brightness times the player's
  colour at 0.72 (`Kit.Tinted`); the ancient one stays on the Decks and Sources tabs. The name is centred in its band
  and lifted 0.25 em.
- The leader's foil sheen runs along the neon lines. The stats box keeps the old frame's dark wash of the colour.

Rejected: the game's textured frames dyed dark or bright (too far from the neon look), and a second bevel line
round the edge (busy at small card sizes).
