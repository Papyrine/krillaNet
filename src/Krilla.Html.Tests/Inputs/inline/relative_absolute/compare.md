# inline/relative_absolute

# An absolute box inside a positioned inline element

An inline element with a `position` is what an absolute box inside it is placed against, and this engine
went past it to the nearest block. A tooltip or a badge in a line of text was at the corner of the page.

With the element on one line, it is its padding box. On several it runs from the START of the first line
to the END of the last, so the right edge can be to the left of the left edge. The width is then nothing,
and `right: 0` is measured from the end of the last line all the same.

- **`#tl` to `#neg`** are the offsets, on one line.
- **`#moved`** has an offset on the element, and both go along.
- **`#wraptl` to `#wrapfill`** are on two lines.
- **`#empty` and `#emptybr`** are in an element with nothing else in it.
- **`#mid` to `#nest`** are something in between: a larger word, an image, an inline-block, and another
  positioned element, which wins. In **`#outer`** the inline element has no `position` and the block has.
- **`#div` to `#center`** are block boxes, with widths and `auto` margins.
- **`#fixed`** is a second element on the line.
- **`#blk` and `#blk2`** have a block in the element, which splits it in two.
- **`#pad` and `#padbr`** have padding. The background is drawn whole before the words in it, or the last
  piece of it covers the edge of the `f`.

**Boxes**: 126 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

