# table/absolute_parts

# Absolutely positioned table parts

An absolute `<td>` with no offsets belongs where it was written: after the cell before it, at the top of
its row. It went to the left edge of the table.

It takes no column and no room, so the cells either side of it meet. It is a block, with the size of its
own content, and an offset is from the nearest positioned ancestor as for any other.

- **`#mid` to `#two`** are the places in a row.
- **`#row2` to `#margin`** have a second row, spacing, padding, offsets and margins.
- **`#collapse`** is the other border model.
- **`#span` and `#rowspan`** come after a cell across two columns or two rows.
- **`#tr` to `#trlast`**, **`#tbody`** and **`#thead`** are a row and a row group. **`#caption`** is a caption.
- **`#float`** is a `<td>` with `float`, which a browser moves out of the row in the same way.
- **`#div`**, **`#stray`** and **`#txt`** to **`#txt5`** are things that are not table parts, in a table made
  with `display`.
- **`#strayf` to `#strayinr`** are cells with no table round them. A float between two of them parts them
  into two tables, and an absolute box does not.
- **`#looserow` to `#looserow3`** are rows with bare text in them.
- **`#cmid` to `#cbot`** are cells with nothing in them but an absolute box, which goes where the content
  would, so in the middle of the cell or at its bottom.

**Boxes**: 408 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

