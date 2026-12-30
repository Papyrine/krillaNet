# inline/edge_spaces

# White space at the edge of an inline element

A space collapses with one in another element, and the first of them stays.

- **`#spaceend` to `#spacemid`** have a space alone in an element. At either end of the line it goes.
- **`#spacetwice` and `#spacewide`** have one on each side of an opening tag. The second goes.
- **`#padspace` to `#padend`** have padding between them, which does not keep them apart. A space
  before the closing padding of the last element on a line goes too.
- **`#pretwo` to `#preends`, and `#prewraptwo` to `#prewrapends`,** are `pre` and `pre-wrap`. A space
  that is preserved stays at the end of the line, counts towards its width, and is aligned with it.
  One where the line wraps hangs off the end instead.
- **`#nowrapfloat` to `#mixed`** have a space at the end of text that does not wrap, which goes, and
  was counted in the width of a box sized by its content.
- **`#prewrapsoft` and `#prewrapsoftcentre`** are aligned lines that wrap at a preserved space.

The pixels that differ are the first line of the last two of those. The browser starts it a 64th of a
pixel further left, at 15.98 and 7.98.

**Boxes**: 123 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

