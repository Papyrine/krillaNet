# position/static_margins

# The margins of an absolute box that goes to its static position

The static position is where the box's MARGIN box would have been, so with `top` and `bottom` both
auto its top margin still applies, and the same across. They were dropped, leaving the border box at
the position itself.

- **`#across` and `#down`** have an offset on one axis only, and the other still takes its margin.
- **`#percent`** resolves against the containing block, which is the page here and not the frame:
  81.6px rather than 38.
- **`#after`** goes below the margin of the box before it, not at that box's bottom edge.
- **`#between`** adds its own margin to that one. The two do not collapse, the box being out of
  flow, and `#next` shows that the in-flow pair around it still do.
- **`#escaping`** is before the first child of a box whose margin leaves through the top. The
  position is the box's own top edge once it has moved, and the margin is not counted again.
- **`#auto`** is unmoved: with nothing to share, an auto margin is zero.
- **`#moved`** is declared in a float, so the position and the margin both travel with it.

**Boxes**: 34 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

