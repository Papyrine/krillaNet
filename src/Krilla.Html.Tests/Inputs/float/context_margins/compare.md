# float/context_margins

# The margins of a box beside a float

A box with an `overflow` goes beside a float. Its margins were taken out of the room that was left, on
both sides, and it was not moved by the left one.

A margin on the side of the float is measured from the container, and the float is inside it. So it
does nothing until it reaches past the float.

- **`#plain` to `#negative`** are that margin: none, less than the float, more, and below zero.
- **`#far` and `#both`** are the margin on the other side, which does come out of the width.
- **`#auto`** is nothing.
- **`#right` to `#rightnegative`** are the same with the float on the right.
- **`#ratio` and `#padded`** are a box that does not fill the room, and one with padding.

**Boxes**: 38 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

