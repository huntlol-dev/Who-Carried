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
