# block/double_borders

# block/double_borders

`border-style: double` at the widths that do not divide by three, at its corners, and beside other
styles. `block/border_styles` has two doubles in it and both are 6px, where a plain third and the rule
below give the same answer.

## How the width divides

CSS says only that the two lines and the space between them add up to the border's width. Measured
out of Chromium at every width from 1 to 24:

- Each line is `(width + 1) / 3` pixels, floored, and the space takes what is left. So 4px is 1/2/1,
  5px is 2/1/2, 7px is 2/3/2 and 8px is 3/2/3.
- Below three pixels there is no room for two lines and a space, so the edge is **solid**.

This drew each line a plain third of the width. That agrees where the width divides by three and
smears both lines over a neighbouring pixel everywhere else, and it left a 1px or 2px double visibly
paler than the solid border it should have been.

## How it turns a corner

Two nested frames, not four pairs of lines. Each side used to be stroked from corner to corner like
a dash, so the lines crossed and every corner was a small grid. Where all four edges are double and
share a colour the border is two rings; where they do not, each side draws its share of those rings
through the trapezium a solid edge would have filled, which is what mitres `#colours` and joins
`#beside` to its solid neighbours.

A radius comes free with that, since a ring already knows how to curve. It used to be reported as
unsupported.

## The rows

| | |
|---|---|
| `#one`, `#two` | Too thin to divide, so solid |
| `#four`, `#five` | The two remainders of a division by three |
| `#six`, `#twenty` | Corners at an exact third, and at a width where the lines are thick |
| `#colours` | Four colours, so four mitres |
| `#widths` | Four widths, each dividing on its own, with a solid 2px edge among them |
| `#beside` | A double edge between solid ones |
| `#top` | One side alone |
| `#faint` | Translucent, which would show the rings if they overlapped |
| `#rounded`, `#rounded-thin` | A radius on two lines, and on an edge too thin for two |

## Residual

SSIM 1.0000, and no differing pixel is outside a corner except in `#faint`, where the two engines
round the alpha composite one unit apart. `#widths` and `#beside` are the mitre seam
`block/bevelled_borders` records. The two rounded rows differ on the arc's antialiased pixels, and a
plain solid ring of the same radius differs by as much, so that is not something the double brings.

**Boxes**: 15 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0023 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

