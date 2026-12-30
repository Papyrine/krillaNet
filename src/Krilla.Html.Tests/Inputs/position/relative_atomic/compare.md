# position/relative_atomic

Relative offsets on the boxes that are laid out in one place and then moved to another. Geometry is
exact and the page is pixel-identical to Chrome.

`position/relative` covers a block, which is laid out where it belongs. Everything here is laid out
at the origin first, because where it goes depends on a size that is not known yet.

## What it found

**The offset was cancelled.** It was applied as the last step of laying a box out, and the caller
then moved the box to its place by the difference between that place and where the box was. The
difference includes the offset. So a float, an inline-block, a cell and a floated table all came out
as though `position: relative` had not been written.

**A row and a row group never had one.** Neither is laid out as a box of its own, so nothing worked
their offsets out.

**The offset reached baselines and centring.** CSS moves the box and nothing outside it. A line
read an inline-block's baseline from content that had already moved, which put its neighbour 10px
low, and so did a baseline-aligned flex line. A cell centring its content measured the moved box.

**A percentage took the wrong width.** On a cell or a row it is a share of the row, which leaves out
the spacing at either end. On an inline-block it is a share of the whole container, margins
included.

## The rows

| | |
|---|---|
| `#block`, `#flex` | Were already right |
| `#floats`, `#inline` | The neighbour stays where it would have been |
| `#far` | The other two edges, with margins |
| `#cell`, `#table` | A cell, then a floated table |
| `#parts` | A row, then a row group |
| `#percent` | 25% on a cell, a float and an inline-block with a margin |
| `#baselines`, `#items`, `#centred` | Content that moves inside a box something else measures |
| `#nested` | A cell in a table in a float, each with an offset of its own |
| `#sticky` | Offsets that are limits, on a cell and a float |

`#sticky` is here because `sticky` used to be read as `relative`. That did no harm to a header cell
while a cell ignored its offset, and would have moved every such cell down by its `top` once it did
not.

The neighbours are kept clear of the moved float and inline-block. Which of the two is on top when
they overlap is a question about painting, and this scenario does not ask it.

There is no text and every box is sized, so nothing here depends on a font beyond the width of a
space.

**Boxes**: 93 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

