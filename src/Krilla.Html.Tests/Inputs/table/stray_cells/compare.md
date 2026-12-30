# table/stray_cells

# Table parts with no table round them

`display: table-cell` on a `div` with no table round it filled its container. A browser puts an
anonymous table round each run of such parts, and it is as wide as its content.

- **`#one` to `#wraps`** are cells alone and side by side. A margin on a cell does nothing.
- **`#texts` to `#blockbetween`** have something between them. White space joins two cells into one
  table, and text or a block separates them.
- **`#row` to `#grouptext`** are the other parts. Text straight in a row gets a cell of its own.
- **`#span` and `#spancell`** are in an inline element, where the table is on the line.
- **`#spacing` and `#collapse`** show that the table inherits both properties from the parent.
- **`#centre` and `#align`** differ: `text-align` does not move the table and the `align` attribute
  does.
- **`#float` and `#absolute`** are blocks, whatever their `display` was.
- **`#beside`** goes beside a float, as any table does, and **`#column`** has a column.
- **`#flex`** has them as flex items, which are plain blocks.
- **`#intable` to `#inlineb`** are inside other boxes, and **`#hidden`** has a `display: none` between
  two cells, which does not separate them.

**Boxes**: 122 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

