# table/fixed_columns

# A `<col>` against the first row

With `table-layout: fixed` the columns come from the `<col>`s and the cells of the first row. A `<col>`
with a width wins. The larger of the two did.

- **`#colbig` to `#cellpct`** give both, in pixels and percentages.
- **`#colauto` and `#colzeropct`** have a `<col>` that says nothing, and the cell counts.
- **`#span` to `#spanthree`** and **`#padspan`** have a cell across columns, whose width is split equally
  over the ones with none of their own.
- **`#spacing` and `#pad`** have gaps, and padding on the cell.
- **`#group`** has a width on a `<colgroup>`.

**Boxes**: 130 matched, worst offset 0.00px, worst size 0.00px.

| Reference (Chrome) | Krilla.Html |
| --- | --- |
| **Page 1** | **Page 1. AE 0.0000 · SSIM 1.0000** |
| <img src="reference_0001.png" width="480"> | <img src="result%23page_0001.verified.png" width="480"> |

