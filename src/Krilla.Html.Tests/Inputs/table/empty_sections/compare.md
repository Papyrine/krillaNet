# table/empty_sections

# A row group with no rows

A `tbody` with no rows was left out of the grid, so it had no place and took none of the height a
table has to share.

- **`#only` to `#both`** have an empty `tbody` alone, under a head, over a foot and between the two.
  It takes all of the extra height.
- **`#beside` and `#after`** have a second `tbody` with a row. The share is in proportion to height,
  so the empty one takes nothing. **`#twoempty` and `#justtwo`** have two empty ones, which share
  equally.
- **`#emptyhead` to `#headtwo`, and `#emptyhead2`** have an empty `thead` or `tfoot`, which takes a
  share only where there is no `tbody`.
- **`#natural` to `#naturalthree`** have no declared height. An empty group is then zero high and
  sits at the end of the group before it, with no `border-spacing` of its own.
- **`#collapsed`** is the other border model.
- **`#zero` to `#emptyzero`** have a group holding a row with no cells.
- **`#width` and `#stretch`** give the table a width and padding, and a flex container to stretch it.

The background on an empty group is not painted, however tall it is: a row's background and a group's
are drawn behind their cells, and there are none.

**Boxes**: 153 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

