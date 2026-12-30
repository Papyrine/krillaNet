# block/border_radius_sides

# block/border_radius_sides

`border-radius` on a box whose border is **not** one uniform ring. The radius was honoured on the
fill underneath and lost on the frame over it, so a callout with `border-left` and a radius came out
with a rounded background inside square corners — and the diagnostic reported it rather than the
painter drawing it.

## How it is drawn

Not by building the curve into each side's outline. That would mean splitting an arc at the corner
and solving for where two edges of different widths hand over, per corner, per band.

Instead the trapezium each mitred edge already fills becomes a **clip**, and the full rounded ring
is drawn through it in that side's colour. Two things fall out for free:

- The diagonal bounding the trapezium — outer corner to inner corner — is where a browser
  transitions between two adjacent colours, so the split is right without computing it. `#widths`
  is the row that shows it is not 45° everywhere: with edges of 3, 12, 6 and 9 pixels, each corner
  hands over on its own angle.
- The arc is drawn by the same `RoundedBox` a uniform border already used, so there is one
  implementation of the curve rather than two that could disagree.

A band is the same construction between two nested rounded rectangles, which is why `#groove` — two
bands per side rather than one — needed nothing extra.

Square borders keep the polygon path untouched. That is what leaves every existing scenario
identical: the clip is reached only when a radius is actually asked for.

## The rows

| | |
|---|---|
| `#one` | One bordered side, the case the diagnostic used to report |
| `#two` | Two colours meeting on a corner diagonal |
| `#four` | Four colours, so every corner is a transition |
| `#widths` | Edges of 3/12/6/9px, where no corner splits at 45° |
| `#thick` | Radius under the border width, so the inner corner comes to a point |
| `#groove` | Two bands per side, each a ring of its own |

## How far a side reaches

A curved corner reaches further in than its side is wide. With nothing on the side beside it, that part belongs
to the bordered side as well, so the clip runs on along its diagonals past the inner corners. It stops where the
curves do. Reaching across the box, it left a faint line of the left side's colour round the right-hand corners of
`#one`.

The background and the border are drawn together inside one rounded clip here, no border hiding the
background's edge all the way round. `block/rounded_backgrounds` measures that.

## Residual

SSIM 0.9996. Half of what differs is letters in another third of a pixel, PDFium cutting the widths of the
glyphs to whole numbers. The other half is a seam a pixel wide where two sides meet: two antialiased fills on a
diagonal do not add up to full coverage, as `block/bevelled_borders` records.

A dashed, dotted or double side with a radius is still reported. It is drawn along its own centre line and does
not follow the curve.

**Boxes**: 8 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0017 · SSIM 0.9996** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

