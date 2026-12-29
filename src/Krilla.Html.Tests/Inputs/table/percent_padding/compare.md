# table/percent_padding

# A percentage padding on a cell

A percentage padding on a cell is of its row's width. Aligning the cell's content took it from the
cell's own width instead, so the content sat too low, by up to 14px here.

- **`#filled` to `#filledbottom`** also have a percentage height in the cell, which is of what the
  padding leaves.
- **`#plain` to `#bottom`** are each alignment without one.
- **`#spaced` and `#collapsed`** change the spacing. A row leaves out the spacing at either end of
  the table, so it is narrower than the table by twice that.
- **`#nested`** puts the padding on a block in the cell instead, where it is of the cell.

Chromium sizes the rows with the padding taken of the TABLE's width, and then places the content with
it taken of the row's. `#plain` and `#top` are where the two differ: the row is a fraction of a pixel
taller than its content and the padding drawn.

**Boxes**: 91 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

