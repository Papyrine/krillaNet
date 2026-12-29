# table/cell_limits

# min-height and max-height on a table cell

CSS 2.1 §10.7 leaves both undefined on a cell, a row and a group. Chromium ignores them, and a
`min-height` on a cell was honoured here.

- **`#min` to `#maxheight`** are the two on a cell, with and without a `height`, which still counts.
- **`#minpercent`** is a percentage of a table that has a height.
- **`#row` and `#rowmax`** are the two on a row.
- **`#child`, `#childmin` and `#capped`** put a percentage in the cell. It is of the cell's `height`,
  neither raised nor lowered by the limit.
- **`#beside` and `#baseline`** are a second cell in the row.
- **`#table`, `#tablemax` and `#tablemaxheight`** are the two on the table itself, where they do count.
- **`#border`, `#collapsed` and `#hidden`** are a cell with a border, in each model, and one that
  clips, which is no reason to honour the limit either.

**Boxes**: 110 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

