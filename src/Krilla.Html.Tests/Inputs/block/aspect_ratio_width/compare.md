# block/aspect_ratio_width

# The width an aspect-ratio takes from a height

`block/aspect_ratio` is the height out of a width. With a `height` and no `width` it goes the other
way, and such a box filled its container.

- **`#plain` to `#margin`** are a block. What it does not fill goes to its margins, so `auto` centres
  it, as it does a box stopped by a `max-width`.
- **`#padded` and `#sized`** are the box the ratio is of, which is the one `box-sizing` names.
- **`#max` to `#minheight`** are the limits. Those on the height are applied before the ratio and those
  on the width after.
- **`#wide`** hangs out of its container and **`#both`** has a width, so there is nothing to take.
- **`#percent` and `#loose`** are a percentage height, with and without something to be of.
- **`#word` to `#childauto`** are the least width, the longest word in the box. An `overflow` or any
  `min-width` turns it off.
- **`#floated` to `#absoluteall`** are floats, inline-blocks and absolute boxes. An offset at each end
  gives a height too, but only where the width is not settled the same way.
- **`#item` to `#columnstart`** are flex items, and **`#shrink` and `#cell`** what sizes itself from one.
- **`#minonly` to `#maxonlyfloat`** have no height, only a limit on one. It still bounds the width.
- **`#flexbox` to `#aligned`** are other kinds of block, and **`#floatfree`** has only the ratio.

**Boxes**: 135 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

