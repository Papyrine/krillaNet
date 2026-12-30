# table/inline_table_baseline

# The baseline of a table

An inline-table is on the line by its first row.

- **`#pad` to `#lowest`** have no cell aligned by its text. The row's baseline is then the bottom of the
  lowest content.
- **`#span` to `#onebase`** have a cell across rows, which counts only where it is aligned by its text.
- **`#head` to `#emptytbody`** have their groups in another order, or a first one with nothing in it.
- **`#captiononly`** has no row, and is on the line by its bottom margin.
- **`#ibtable` to `#ibinline`** put a table in an inline-block, whose baseline is its last line of text.
  A table has none to give, so with nothing else it is on the line by its bottom margin.
- **`#flex` and `#flexitem`** are aligned by it in a flex container.
- **`#tbm` to `#fbm`** have margins and too little room.

**Boxes**: 200 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

